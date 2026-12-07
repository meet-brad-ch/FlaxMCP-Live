using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// Frame and GPU profiles of the live editor. The bridge turns the engine profiler on for the sampled frames and sets
/// it back to its state before the call.
/// </summary>
[McpServerToolType]
public sealed class EditorProfileTools
{
    /// <summary>The most frames of one profile.</summary>
    internal const int MaxFrames = 300;

    /// <summary>The most passes that a GPU profile returns.</summary>
    internal const int MaxTop = 100;

    /// <summary>The bridge client that samples the frames.</summary>
    private readonly IFlaxProfileClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Samples the frames through the bridge.</param>
    public EditorProfileTools(IFlaxProfileClient client)
    {
        _client = client;
    }

    /// <summary>Samples the editor's frame statistics.</summary>
    /// <param name="frames">The frames to sample.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The statistics over the sampled frames.</returns>
    /// <exception cref="McpException">frames is out of range.</exception>
    [McpServerTool(Name = "editor_frame_stats", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Samples the live editor's frames. Returns the mean and largest update, physics, CPU draw and GPU draw " +
        "times. Also returns the draw calls and triangles of the last frame, and the process and GPU memory. The " +
        "profile ends at the frame count or after 3 s, whichever comes first. An editor without focus draws " +
        "about 15 frames a second. The engine profiler runs during the call, and the call then sets it back to " +
        "its earlier state. Not available in headless mode."
    )]
    public Task<FlaxFrameStats> GetFrameStatsAsync(
        [Description("Frames to sample, 1..300.")] int frames = 30,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.CheckRange(frames, 1, MaxFrames, nameof(frames));
        return _client.GetFrameStatsAsync(frames, cancellationToken);
    }

    /// <summary>Samples the GPU time of each render pass.</summary>
    /// <param name="frames">The frames to sample.</param>
    /// <param name="top">The number of slowest passes to return.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The passes over the sampled frames.</returns>
    /// <exception cref="McpException">frames or top is out of range.</exception>
    [McpServerTool(Name = "editor_gpu_profile", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Samples the live editor's frames and returns the mean and largest GPU time of each render pass, slowest " +
        "first. The list holds the render tasks one level below the frame, for example 'Render Frame' and 'GUI'. " +
        "It also holds their passes two levels below the frame, for example 'Render Frame > Shadow Maps'. Also " +
        "returns the frame's whole GPU time. The profile ends at the frame count or after 3 s, whichever comes " +
        "first. The engine profiler runs during the call, and the call then sets it back to its earlier state. " +
        "Not available in headless mode."
    )]
    public Task<FlaxGpuProfile> GetGpuProfileAsync(
        [Description("Frames to sample, 1..300.")] int frames = 30,
        [Description("The number of slowest passes to return, 1..100.")] int top = 20,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.CheckRange(frames, 1, MaxFrames, nameof(frames));
        ToolArgumentChecks.CheckRange(top, 1, MaxTop, nameof(top));
        return _client.GetGpuProfileAsync(frames, top, cancellationToken);
    }
}
