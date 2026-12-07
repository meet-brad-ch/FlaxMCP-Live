using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the world query requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientWorldTests : IDisposable
{
    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>A ray sends its start and direction and reads the hit.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task RaycastAsync_SendsTheRayAndReadsTheHit()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"hit\":true,\"point\":{\"x\":3000,\"y\":250,\"z\":3000},\"normal\":{\"x\":0,\"y\":1,\"z\":0}," +
            "\"distance\":1001,\"actorId\":\"terrain-id\",\"actorName\":\"Ground\"}}",
            cancellationToken,
            "raycast",
            "\"origin\":{\"x\":3000,\"y\":1251,\"z\":3000},\"direction\":{\"x\":0,\"y\":-1,\"z\":0}"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxRaycastHit hit = await client.RaycastAsync(
            new FlaxVector3(3000, 1251, 3000), new FlaxVector3(0, -1, 0), null, false, cancellationToken);
        await serverTask;

        Assert.True(hit.Hit);
        Assert.Equal(250, hit.Point!.Y);
        Assert.Equal("Ground", hit.ActorName);
    }

    /// <summary>A height request sends x and z with their full precision and reads the height.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetTerrainHeightAsync_SendsThePointAndReadsTheHeight()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"height\":249.99998,\"terrainId\":\"terrain-id\",\"terrainName\":\"Ground\"}}",
            cancellationToken,
            "terrain_height",
            "\"x\":5000000.25,\"z\":-300"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxTerrainHeight height = await client.GetTerrainHeightAsync(5_000_000.25, -300, cancellationToken);
        await serverTask;

        Assert.Equal(249.99998, height.Height);
        Assert.Equal("terrain-id", height.TerrainId);
    }
}
