namespace FlaxMcp.Flax;

/// <summary>A time over the sampled frames.</summary>
/// <param name="MeanMs">The mean, in milliseconds.</param>
/// <param name="MaxMs">The largest value of one frame, in milliseconds.</param>
public sealed record FlaxTiming(double MeanMs, double MaxMs);

/// <summary>The frame statistics of the editor over the sampled frames.</summary>
/// <param name="FramesSampled">The frames that the profile read. Fewer than requested when the time limit ended it.</param>
/// <param name="Seconds">The time that the sampling took.</param>
/// <param name="Fps">The engine's frames-per-second counter at the end.</param>
/// <param name="UpdateMs">The update time on the CPU.</param>
/// <param name="PhysicsMs">The physics time on the CPU, over the frames with a physics time; 0 ms without one.</param>
/// <param name="PhysicsFrames">
/// The sampled frames for which the engine reported a physics time above 0 ms. The engine reports a value below 0 ms
/// for the other frames, and the profile leaves those out.
/// </param>
/// <param name="DrawCpuMs">The draw time on the CPU, without the wait for the display.</param>
/// <param name="DrawGpuMs">The draw time on the GPU.</param>
/// <param name="DrawCalls">The draw calls of the last sampled frame.</param>
/// <param name="Triangles">The triangles of the last sampled frame.</param>
/// <param name="Vertices">The vertices of the last sampled frame.</param>
/// <param name="ProcessMemoryMb">The physical memory that the editor process uses, in MiB.</param>
/// <param name="GpuMemoryUsedMb">The GPU memory that the engine uses (its estimate), in MiB.</param>
/// <param name="GpuMemoryTotalMb">The GPU memory that the driver reports, in MiB.</param>
/// <param name="ProfilerWasEnabled">The engine profiler was on before the call. The call sets it back to this state.</param>
public sealed record FlaxFrameStats(
    int FramesSampled,
    double Seconds,
    int Fps,
    FlaxTiming UpdateMs,
    FlaxTiming PhysicsMs,
    int PhysicsFrames,
    FlaxTiming DrawCpuMs,
    FlaxTiming DrawGpuMs,
    long DrawCalls,
    long Triangles,
    long Vertices,
    long ProcessMemoryMb,
    long GpuMemoryUsedMb,
    long GpuMemoryTotalMb,
    bool ProfilerWasEnabled);

/// <summary>One render pass of a GPU profile.</summary>
/// <param name="Path">The pass and its parents below the frame, joined by " > ", for example "Render Frame > Fog".</param>
/// <param name="Depth">1 for a render task, 2 for a pass inside it.</param>
/// <param name="MeanMs">The mean GPU time a frame, in milliseconds.</param>
/// <param name="MaxMs">The largest GPU time of one frame, in milliseconds.</param>
public sealed record FlaxGpuPass(string Path, int Depth, double MeanMs, double MaxMs);

/// <summary>The GPU time of each render pass over the sampled frames.</summary>
/// <param name="FramesSampled">The frames that the profile read. Fewer than requested when the time limit ended it.</param>
/// <param name="Seconds">The time that the sampling took.</param>
/// <param name="FrameGpuMs">The GPU time of the whole frame.</param>
/// <param name="Passes">The slowest passes, slowest first.</param>
/// <param name="PassCount">The number of passes that the frames had, before the cut to the slowest.</param>
/// <param name="ProfilerWasEnabled">The engine profiler was on before the call. The call sets it back to this state.</param>
public sealed record FlaxGpuProfile(
    int FramesSampled,
    double Seconds,
    FlaxTiming FrameGpuMs,
    IReadOnlyList<FlaxGpuPass> Passes,
    int PassCount,
    bool ProfilerWasEnabled);
