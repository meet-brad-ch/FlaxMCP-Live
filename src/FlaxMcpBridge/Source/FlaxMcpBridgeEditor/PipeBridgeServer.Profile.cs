using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The frame and GPU profiles: the engine profiler runs for the sampled frames, a handler of Scripting.Update reads
/// ProfilingTools once a frame, and the profiler goes back to its state before the request.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The frames of a profile without a frame count.</summary>
    private const int DefaultProfileFrames = 30;

    /// <summary>The most frames of one profile.</summary>
    private const int MaxProfileFrames = 300;

    /// <summary>The passes of a GPU profile without a count.</summary>
    private const int DefaultProfileTop = 20;

    /// <summary>The most passes of one GPU profile.</summary>
    private const int MaxProfileTop = 100;

    /// <summary>The longest time of one profile, in milliseconds. Less than the request limit.</summary>
    private const int ProfileTimeLimitMilliseconds = 3000;

    /// <summary>The deepest GPU event that a GPU profile reports: 1 is a render task, 2 is a pass inside it.</summary>
    private const int MaxPassDepth = 2;

    /// <summary>The text between the names of a pass's path.</summary>
    private const string PassSeparator = " > ";

    /// <summary>The bytes of one mebibyte.</summary>
    private const ulong BytesPerMebibyte = 1024 * 1024;

    /// <summary>The sum and the largest value of a time over the sampled frames.</summary>
    private sealed class TimingSum
    {
        /// <summary>The sum, in milliseconds.</summary>
        public double Sum = 0;

        /// <summary>The largest value of one frame, in milliseconds.</summary>
        public double Max = 0;

        /// <summary>Adds the value of one frame.</summary>
        /// <param name="milliseconds">The value.</param>
        public void Add(double milliseconds)
        {
            Sum += milliseconds;
            Max = Math.Max(Max, milliseconds);
        }

        /// <summary>The mean and the largest value, rounded to microseconds.</summary>
        /// <param name="frames">The sampled frames; at least 1.</param>
        /// <returns>An object with meanMs and maxMs.</returns>
        public object ToResult(int frames)
        {
            double mean = Math.Round(Sum / frames, 3);
            double max = Math.Round(Max, 3);
            return new { meanMs = mean, maxMs = max };
        }
    }

    /// <summary>The GPU time of one pass over the sampled frames.</summary>
    private sealed class PassSum
    {
        /// <summary>Starts the sum of a pass.</summary>
        /// <param name="depth">1 for a render task, 2 for a pass inside it.</param>
        public PassSum(int depth)
        {
            Depth = depth;
        }

        /// <summary>1 for a render task, 2 for a pass inside it.</summary>
        public int Depth { get; }

        /// <summary>The time.</summary>
        public TimingSum Time { get; } = new();
    }

    /// <summary>The state of one profile. Main thread only, except <see cref="Done"/> and the reads after it.</summary>
    private sealed class ProfileSampler
    {
        /// <summary>Starts a sampler.</summary>
        /// <param name="frames">The frames to sample.</param>
        /// <param name="readPasses">Read the GPU events of each frame.</param>
        /// <param name="profilerWasEnabled">The profiler was on before the request.</param>
        public ProfileSampler(int frames, bool readPasses, bool profilerWasEnabled)
        {
            Frames = frames;
            ReadPasses = readPasses;
            ProfilerWasEnabled = profilerWasEnabled;
        }

        /// <summary>The frames to sample.</summary>
        public int Frames { get; }

        /// <summary>Read the GPU events of each frame.</summary>
        public bool ReadPasses { get; }

        /// <summary>The profiler was on before the request.</summary>
        public bool ProfilerWasEnabled { get; }

        /// <summary>Runs from the start of the profile.</summary>
        public Stopwatch Watch { get; } = Stopwatch.StartNew();

        /// <summary>Completes when the profile ends.</summary>
        public TaskCompletionSource<bool> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The frames sampled.</summary>
        public int Sampled { get; private set; }

        /// <summary>The update time.</summary>
        public TimingSum Update { get; } = new();

        /// <summary>The physics time of the frames with a time above 0 ms.</summary>
        public TimingSum Physics { get; } = new();

        /// <summary>The sampled frames with a physics time above 0 ms.</summary>
        public int PhysicsFrames { get; private set; }

        /// <summary>The draw time on the CPU.</summary>
        public TimingSum DrawCpu { get; } = new();

        /// <summary>The draw time on the GPU.</summary>
        public TimingSum DrawGpu { get; } = new();

        /// <summary>The statistics of the last sampled frame.</summary>
        public ProfilingTools.MainStats Last { get; private set; }

        /// <summary>The passes by path.</summary>
        public Dictionary<string, PassSum> Passes { get; } = new(StringComparer.Ordinal);

        /// <summary>Reads one frame. The handler of Scripting.Update.</summary>
        public void OnUpdate()
        {
            if (Done.Task.IsCompleted)
            {
                return;
            }

            if (Watch.ElapsedMilliseconds >= ProfileTimeLimitMilliseconds)
            {
                Done.TrySetResult(true);
                return;
            }

            ProfilingTools.MainStats stats = ProfilingTools.Stats;
            // The GPU timer queries give their first values some frames after the profiler starts.
            if (stats.DrawGPUTimeMs <= 0f)
            {
                return;
            }

            TakeFrame(stats);
            if (Sampled >= Frames)
            {
                Done.TrySetResult(true);
            }
        }

        /// <summary>Adds one frame's statistics and, for a GPU profile, its passes.</summary>
        /// <param name="stats">The frame's statistics.</param>
        private void TakeFrame(ProfilingTools.MainStats stats)
        {
            Sampled++;
            Last = stats;
            Update.Add(stats.UpdateTimeMs);
            // The engine's value is the end of the last physics step minus the start of the next one (Time.cpp,
            // OnTickEnd). In the editor it often reads about -16.65 ms, minus one 60 Hz step (measured 2026-12-07):
            // only a value above 0 ms is a time.
            if (stats.PhysicsTimeMs > 0f)
            {
                Physics.Add(stats.PhysicsTimeMs);
                PhysicsFrames++;
            }

            DrawCpu.Add(stats.DrawCPUTimeMs);
            DrawGpu.Add(stats.DrawGPUTimeMs);
            if (ReadPasses)
            {
                TakePasses(ProfilingTools.EventsGPU);
            }
        }

        /// <summary>Adds one frame's GPU events to the passes, by their path below the frame.</summary>
        /// <param name="events">The frame's GPU events, parents before children.</param>
        private void TakePasses(ProfilerGPU.Event[] events)
        {
            var frameTimes = new Dictionary<string, double>(StringComparer.Ordinal);
            var names = new string[MaxPassDepth + 1];
            foreach (ProfilerGPU.Event gpuEvent in events)
            {
                int depth = gpuEvent.Depth;
                if (depth > MaxPassDepth)
                {
                    continue;
                }

                names[depth] = ReadEventName(gpuEvent);
                if (depth == 0)
                {
                    continue;
                }

                string path = string.Join(PassSeparator, names, 1, depth);
                frameTimes.TryGetValue(path, out double before);
                frameTimes[path] = before + gpuEvent.Time;
                if (!Passes.ContainsKey(path))
                {
                    Passes[path] = new PassSum(depth);
                }
            }

            foreach (KeyValuePair<string, PassSum> pass in Passes)
            {
                frameTimes.TryGetValue(pass.Key, out double milliseconds);
                pass.Value.Time.Add(milliseconds);
            }
        }

        /// <summary>Reads a GPU event's name: a pointer to the engine's UTF-16 text.</summary>
        /// <param name="gpuEvent">The event.</param>
        /// <returns>The name.</returns>
        private static unsafe string ReadEventName(ProfilerGPU.Event gpuEvent)
        {
            return new string(gpuEvent.Name);
        }
    }

    /// <summary>Samples the editor's frame statistics.</summary>
    /// <param name="frames">The frames to sample, 1 to 300.</param>
    /// <returns>The statistics over the sampled frames.</returns>
    /// <exception cref="ArgumentException">frames is out of range.</exception>
    /// <exception cref="InvalidOperationException">The editor runs headless, or it drew no frame with GPU data.</exception>
    private static async Task<object> GetFrameStatsAsync(int frames)
    {
        CheckProfileRange(frames, MaxProfileFrames, "frames");
        ProfileSampler sampler = await RunProfileAsync(frames, false);
        return BuildFrameStats(sampler);
    }

    /// <summary>Samples the GPU time of each render pass.</summary>
    /// <param name="frames">The frames to sample, 1 to 300.</param>
    /// <param name="top">The number of slowest passes to return, 1 to 100.</param>
    /// <returns>The passes over the sampled frames.</returns>
    /// <exception cref="ArgumentException">frames or top is out of range.</exception>
    /// <exception cref="InvalidOperationException">The editor runs headless, or it drew no frame with GPU data.</exception>
    private static async Task<object> GetGpuProfileAsync(int frames, int top)
    {
        CheckProfileRange(frames, MaxProfileFrames, "frames");
        CheckProfileRange(top, MaxProfileTop, "top");
        ProfileSampler sampler = await RunProfileAsync(frames, true);
        return BuildGpuProfile(sampler, top);
    }

    /// <summary>Checks that a count lies between 1 and its largest value.</summary>
    /// <param name="value">The count.</param>
    /// <param name="max">The largest value.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <exception cref="ArgumentException">The count is out of range.</exception>
    private static void CheckProfileRange(int value, int max, string name)
    {
        if (value < 1 || value > max)
        {
            throw new ArgumentException($"{name} {value} is out of range: it must be 1..{max}.");
        }
    }

    /// <summary>Runs one profile and sets the profiler back to its state before it.</summary>
    /// <param name="frames">The frames to sample.</param>
    /// <param name="readPasses">Read the GPU events of each frame.</param>
    /// <returns>The finished sampler, with at least one frame.</returns>
    /// <exception cref="InvalidOperationException">The editor runs headless, or it drew no frame with GPU data.</exception>
    private static async Task<ProfileSampler> RunProfileAsync(int frames, bool readPasses)
    {
        var sampler = (ProfileSampler)await InvokeOnUpdateAsync(() => StartProfile(frames, readPasses));
        try
        {
            await sampler.Done.Task;
        }
        finally
        {
            await InvokeOnUpdateAsync(() => StopProfile(sampler));
        }

        if (sampler.Sampled == 0)
        {
            throw new InvalidOperationException(
                $"The editor drew no frame with GPU times within {ProfileTimeLimitMilliseconds} ms of the profile's start.");
        }

        return sampler;
    }

    /// <summary>Turns the profiler on and starts the sampling. Main thread only.</summary>
    /// <param name="frames">The frames to sample.</param>
    /// <param name="readPasses">Read the GPU events of each frame.</param>
    /// <returns>The sampler.</returns>
    /// <exception cref="InvalidOperationException">The editor runs headless.</exception>
    private static object StartProfile(int frames, bool readPasses)
    {
        if (Engine.IsHeadless)
        {
            throw new InvalidOperationException("A profile needs a GPU, and a headless editor draws nothing.");
        }

        bool wasEnabled = ProfilingTools.Enabled;
        var sampler = new ProfileSampler(frames, readPasses, wasEnabled);
        ProfilingTools.Enabled = true;
        Scripting.Update += sampler.OnUpdate;
        return sampler;
    }

    /// <summary>Stops the sampling and sets the profiler back to its state before the profile. Main thread only.</summary>
    /// <param name="sampler">The sampler.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    private static object StopProfile(ProfileSampler sampler)
    {
        Scripting.Update -= sampler.OnUpdate;
        ProfilingTools.Enabled = sampler.ProfilerWasEnabled;
        return new object();
    }

    /// <summary>The answer of a frame statistics request.</summary>
    /// <param name="sampler">The finished sampler, with at least one frame.</param>
    /// <returns>The statistics.</returns>
    private static object BuildFrameStats(ProfileSampler sampler)
    {
        int frames = sampler.Sampled;
        ProfilingTools.MainStats last = sampler.Last;
        double seconds = Math.Round(sampler.Watch.Elapsed.TotalSeconds, 3);
        object updateMs = sampler.Update.ToResult(frames);
        object physicsMs = BuildPhysicsTime(sampler);
        object drawCpuMs = sampler.DrawCpu.ToResult(frames);
        object drawGpuMs = sampler.DrawGpu.ToResult(frames);
        ulong processMemoryMb = last.ProcessMemory.UsedPhysicalMemory / BytesPerMebibyte;
        ulong gpuMemoryUsedMb = last.MemoryGPU.Used / BytesPerMebibyte;
        ulong gpuMemoryTotalMb = last.MemoryGPU.Total / BytesPerMebibyte;
        return new
        {
            framesSampled = frames,
            seconds,
            fps = last.FPS,
            updateMs,
            physicsMs,
            physicsFrames = sampler.PhysicsFrames,
            drawCpuMs,
            drawGpuMs,
            drawCalls = last.DrawStats.DrawCalls,
            triangles = last.DrawStats.Triangles,
            vertices = last.DrawStats.Vertices,
            processMemoryMb,
            gpuMemoryUsedMb,
            gpuMemoryTotalMb,
            profilerWasEnabled = sampler.ProfilerWasEnabled,
        };
    }

    /// <summary>The physics time over the frames with a time above 0 ms: 0 ms when no sampled frame had one.</summary>
    /// <param name="sampler">The finished sampler.</param>
    /// <returns>An object with meanMs and maxMs.</returns>
    private static object BuildPhysicsTime(ProfileSampler sampler)
    {
        if (sampler.PhysicsFrames == 0)
        {
            return new { meanMs = 0.0, maxMs = 0.0 };
        }

        return sampler.Physics.ToResult(sampler.PhysicsFrames);
    }

    /// <summary>The answer of a GPU profile request: the slowest passes first.</summary>
    /// <param name="sampler">The finished sampler, with at least one frame.</param>
    /// <param name="top">The number of slowest passes to return.</param>
    /// <returns>The passes.</returns>
    private static object BuildGpuProfile(ProfileSampler sampler, int top)
    {
        int frames = sampler.Sampled;
        double seconds = Math.Round(sampler.Watch.Elapsed.TotalSeconds, 3);
        List<object> passes = sampler.Passes
            .OrderByDescending(pass => pass.Value.Time.Sum)
            .Take(top)
            .Select(pass => BuildPass(pass.Key, pass.Value, frames))
            .ToList();
        object frameGpuMs = sampler.DrawGpu.ToResult(frames);
        return new
        {
            framesSampled = frames,
            seconds,
            frameGpuMs,
            passes,
            passCount = sampler.Passes.Count,
            profilerWasEnabled = sampler.ProfilerWasEnabled,
        };
    }

    /// <summary>The answer of one pass.</summary>
    /// <param name="path">The pass's path below the frame.</param>
    /// <param name="pass">The pass's sum.</param>
    /// <param name="frames">The sampled frames.</param>
    /// <returns>An object with path, depth, meanMs and maxMs.</returns>
    private static object BuildPass(string path, PassSum pass, int frames)
    {
        double mean = Math.Round(pass.Time.Sum / frames, 3);
        double max = Math.Round(pass.Time.Max, 3);
        return new { path, depth = pass.Depth, meanMs = mean, maxMs = max };
    }
}
