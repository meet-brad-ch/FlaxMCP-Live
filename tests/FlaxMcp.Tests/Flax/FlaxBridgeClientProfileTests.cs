using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the profile requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientProfileTests : IDisposable
{
    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>A frame statistics request sends the frame count and reads the bridge's statistics.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetFrameStatsAsync_SendsFramesAndReadsTheStats()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"framesSampled\":30,\"seconds\":2.1,\"fps\":15," +
            "\"updateMs\":{\"meanMs\":0.5,\"maxMs\":0.9},\"physicsMs\":{\"meanMs\":0.01,\"maxMs\":0.02},\"physicsFrames\":12," +
            "\"drawCpuMs\":{\"meanMs\":1.2,\"maxMs\":1.6},\"drawGpuMs\":{\"meanMs\":8.2,\"maxMs\":9.0}," +
            "\"drawCalls\":637,\"triangles\":153693,\"vertices\":200000,\"processMemoryMb\":571," +
            "\"gpuMemoryUsedMb\":290,\"gpuMemoryTotalMb\":24564,\"profilerWasEnabled\":false}}",
            cancellationToken,
            "frame_stats",
            "\"frames\":30"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxFrameStats stats = await client.GetFrameStatsAsync(30, cancellationToken);
        await serverTask;

        Assert.Equal(30, stats.FramesSampled);
        Assert.Equal(8.2, stats.DrawGpuMs.MeanMs);
        Assert.Equal(637, stats.DrawCalls);
        Assert.Equal(12, stats.PhysicsFrames);
        Assert.False(stats.ProfilerWasEnabled);
    }

    /// <summary>A GPU profile request sends the frame and pass counts and reads the passes in the bridge's order.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetGpuProfileAsync_SendsFramesAndTopAndReadsThePasses()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"framesSampled\":10,\"seconds\":0.7,\"frameGpuMs\":{\"meanMs\":8.2,\"maxMs\":9.0}," +
            "\"passes\":[{\"path\":\"Render Frame\",\"depth\":1,\"meanMs\":7.75,\"maxMs\":8.5}," +
            "{\"path\":\"Render Frame > Fog\",\"depth\":2,\"meanMs\":1.9,\"maxMs\":2.0}]," +
            "\"passCount\":16,\"profilerWasEnabled\":true}}",
            cancellationToken,
            "gpu_profile",
            "\"frames\":10,\"top\":2"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxGpuProfile profile = await client.GetGpuProfileAsync(10, 2, cancellationToken);
        await serverTask;

        Assert.Equal(2, profile.Passes.Count);
        Assert.Equal("Render Frame > Fog", profile.Passes[1].Path);
        Assert.Equal(2, profile.Passes[1].Depth);
        Assert.Equal(16, profile.PassCount);
        Assert.True(profile.ProfilerWasEnabled);
    }
}
