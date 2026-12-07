namespace FlaxMcp.Flax;

/// <summary>The editor's frame and GPU profiles, sampled by the bridge over a number of frames.</summary>
public interface IFlaxProfileClient
{
    /// <summary>Samples the editor's frame statistics.</summary>
    /// <param name="frames">The frames to sample, 1 to 300. The bridge stops earlier after 3 s.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The statistics over the sampled frames.</returns>
    Task<FlaxFrameStats> GetFrameStatsAsync(int frames, CancellationToken cancellationToken = default);

    /// <summary>Samples the GPU time of each render pass.</summary>
    /// <param name="frames">The frames to sample, 1 to 300. The bridge stops earlier after 3 s.</param>
    /// <param name="top">The number of slowest passes to return, 1 to 100.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The passes over the sampled frames.</returns>
    Task<FlaxGpuProfile> GetGpuProfileAsync(int frames, int top, CancellationToken cancellationToken = default);
}

/// <summary>The profile requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxProfileClient
{
    /// <inheritdoc />
    public Task<FlaxFrameStats> GetFrameStatsAsync(int frames, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxFrameStats>(RequireHandshake(), "frame_stats", new { frames }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxGpuProfile> GetGpuProfileAsync(int frames, int top, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxGpuProfile>(RequireHandshake(), "gpu_profile", new { frames, top }, cancellationToken);
    }
}
