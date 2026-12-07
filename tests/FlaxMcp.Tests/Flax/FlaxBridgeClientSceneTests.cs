using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the scene change requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientSceneTests : IDisposable
{
    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>A create sends the path and reads the new scene's id.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateSceneAsync_SendsThePathAndReadsTheId()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"path\":\"C:/Game/Content/Levels/Cave.scene\",\"sceneId\":\"7b5e7d4f-0000-4000-8000-000000000001\"}}",
            cancellationToken,
            "create_scene",
            "\"path\":\"Levels/Cave.scene\""
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxCreatedScene created = await client.CreateSceneAsync("Levels/Cave.scene", cancellationToken);
        await serverTask;

        Assert.Equal("7b5e7d4f-0000-4000-8000-000000000001", created.SceneId);
    }

    /// <summary>An unload sends the id and reads the scenes that stay open.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task UnloadSceneAsync_SendsTheIdAndReadsTheScenes()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"scenes\":[{\"name\":\"Main\",\"sceneId\":\"main-id\"}]}}",
            cancellationToken,
            "unload_scene",
            "\"sceneId\":\"cave-id\""
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxOpenScenes open = await client.UnloadSceneAsync("cave-id", cancellationToken);
        await serverTask;

        Assert.Single(open.Scenes);
        Assert.Equal("Main", open.Scenes[0].Name);
    }
}
