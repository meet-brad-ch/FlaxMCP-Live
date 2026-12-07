using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the actor and prefab requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientActorTests : IDisposable
{
    /// <summary>The details of an actor that the fake bridge returns.</summary>
    private const string ActorJson =
        "{\"mainThreadId\":1,\"id\":\"actor-id\",\"typeName\":\"FlaxEngine.SphereCollider\",\"name\":\"Ball\"," +
        "\"parentId\":\"parent-id\",\"sceneId\":\"scene-id\",\"isActive\":true,\"isActiveInHierarchy\":true,\"layer\":0," +
        "\"layerName\":\"Default\",\"tags\":[],\"transform\":{\"translation\":{\"x\":0,\"y\":0,\"z\":0}," +
        "\"orientation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1},\"scale\":{\"x\":1,\"y\":1,\"z\":1}}," +
        "\"localTransform\":{\"translation\":{\"x\":0,\"y\":0,\"z\":0},\"orientation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1}," +
        "\"scale\":{\"x\":1,\"y\":1,\"z\":1}},\"scripts\":[]}";

    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>A collider request sends the shape and its size, and reads the collider's details.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateColliderAsync_SendsTheShapeAndReadsTheActor()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":" + ActorJson + "}",
            cancellationToken,
            "create_collider",
            "\"shape\":\"sphere\",\"radius\":25"
        );
        FlaxBridgeClient client = _session.CreateClient();
        var request = new FlaxColliderRequest("sphere", 25, null, null, null, false);

        FlaxActorDetails collider = await client.CreateColliderAsync("parent-id", "Ball", request, cancellationToken);
        await serverTask;

        Assert.Equal("FlaxEngine.SphereCollider", collider.TypeName);
        Assert.Equal("parent-id", collider.ParentId);
    }

    /// <summary>A prefab spawn sends the path and reads the instance and the prefab's id.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SpawnPrefabAsync_SendsThePrefabAndReadsTheInstance()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"actor\":" + ActorJson + ",\"prefabId\":\"prefab-id\"}}",
            cancellationToken,
            "spawn_prefab",
            "\"prefabPath\":\"Prefabs/Crate.prefab\""
        );
        FlaxBridgeClient client = _session.CreateClient();
        var transform = new FlaxActorTransform(new FlaxVector3(0, 0, 0), new FlaxQuaternion(0, 0, 0, 1), new FlaxVector3(1, 1, 1));

        FlaxSpawnedPrefab spawned = await client.SpawnPrefabAsync(
            "Prefabs/Crate.prefab", "Crate1", "scene-id", null, transform, cancellationToken);
        await serverTask;

        Assert.Equal("prefab-id", spawned.PrefabId);
        Assert.Equal("actor-id", spawned.Actor.Id);
    }
}
