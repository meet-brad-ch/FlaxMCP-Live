using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The actor and prefab tools check their values and forward them to the bridge.</summary>
public sealed class EditorActorToolsTests
{
    /// <summary>A unit transform for the prefab spawns.</summary>
    private static readonly FlaxActorTransform Unit =
        new(new FlaxVector3(0, 0, 0), new FlaxQuaternion(0, 0, 0, 1), new FlaxVector3(1, 1, 1));

    /// <summary>A tag and its action reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SetActorTagAsync_ForwardsTheTagAndAction()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        await tool.SetActorTagAsync("abc", "Player", "remove", TestContext.Current.CancellationToken);

        Assert.Equal("Player", client.Tag);
        Assert.Equal("remove", client.Action);
    }

    /// <summary>An action other than add or remove is refused before the bridge is called.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SetActorTagAsync_WithAWrongAction_Throws()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        await Assert.ThrowsAsync<McpException>(
            () => tool.SetActorTagAsync("abc", "Player", "toggle", TestContext.Current.CancellationToken));

        Assert.Null(client.Tag);
    }

    /// <summary>A script removal sends the actor and the type.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task RemoveScriptAsync_ForwardsTheType()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        await tool.RemoveScriptAsync("abc", "Game.Rotator", TestContext.Current.CancellationToken);

        Assert.Equal("Game.Rotator", client.ScriptType);
    }

    /// <summary>A capsule's shape and sizes reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateColliderAsync_ForwardsTheShape()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        var capsule = new FlaxColliderRequest("capsule", 20, 100, null, null, false);
        await tool.CreateColliderAsync("abc", "Body", capsule, TestContext.Current.CancellationToken);

        Assert.Equal(new FlaxColliderRequest("capsule", 20, 100, null, null, false), client.Collider);
    }

    /// <summary>An unknown shape, a radius not above 0, a height below 0, or a mesh without data is refused.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="height">The height.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData("cube", 10.0, 0.0)]
    [InlineData("sphere", 0.0, 0.0)]
    [InlineData("sphere", double.NaN, 0.0)]
    [InlineData("capsule", 10.0, -1.0)]
    [InlineData("mesh", 0.0, 0.0)]
    public async Task CreateColliderAsync_WithAWrongSize_Throws(string shape, double radius, double height)
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        var collider = new FlaxColliderRequest(shape, radius, height, null, null, false);
        await Assert.ThrowsAsync<McpException>(
            () => tool.CreateColliderAsync("abc", "Body", collider, TestContext.Current.CancellationToken));

        Assert.Null(client.Collider);
    }

    /// <summary>A prefab spawn sends the path, the destination and the transform.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SpawnPrefabAsync_ForwardsTheRequest()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        await tool.SpawnPrefabAsync("Prefabs/Crate.prefab", "Crate1", "scene-id", null, Unit, TestContext.Current.CancellationToken);

        Assert.Equal("Prefabs/Crate.prefab", client.Path);
        Assert.Equal("scene-id", client.SceneId);
    }

    /// <summary>A prefab path reaches the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreatePrefabAsync_ForwardsThePath()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        await tool.CreatePrefabAsync("abc", "Prefabs/Crate.prefab", TestContext.Current.CancellationToken);

        Assert.Equal("Prefabs/Crate.prefab", client.Path);
    }

    /// <summary>A path without the .prefab extension is refused before the bridge is called.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreatePrefabAsync_WithoutPrefabExtension_Throws()
    {
        var client = new StubActorClient();
        var tool = new EditorActorTools(client);

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => tool.CreatePrefabAsync("abc", "Prefabs/Crate.scene", TestContext.Current.CancellationToken));

        Assert.Contains(".prefab", error.Message, StringComparison.Ordinal);
        Assert.Null(client.Path);
    }

    /// <summary>An actor client that records its requests.</summary>
    private sealed class StubActorClient : IFlaxActorEditClient
    {
        /// <summary>The tag of the last tag request.</summary>
        public string? Tag { get; private set; }

        /// <summary>The action of the last tag request.</summary>
        public string? Action { get; private set; }

        /// <summary>The type of the last script removal.</summary>
        public string? ScriptType { get; private set; }

        /// <summary>The values of the last collider request.</summary>
        public FlaxColliderRequest? Collider { get; private set; }

        /// <summary>The path of the last prefab request.</summary>
        public string? Path { get; private set; }

        /// <summary>The scene id of the last prefab spawn.</summary>
        public string? SceneId { get; private set; }

        /// <inheritdoc />
        public Task<FlaxActorDetails> SetActorTagAsync(string actorId, string tag, string action, CancellationToken cancellationToken = default)
        {
            Tag = tag;
            Action = action;
            return Task.FromResult<FlaxActorDetails>(null!);
        }

        /// <inheritdoc />
        public Task<FlaxRemovedScript> RemoveScriptAsync(string actorId, string scriptType, CancellationToken cancellationToken = default)
        {
            ScriptType = scriptType;
            return Task.FromResult(new FlaxRemovedScript(actorId, scriptType, []));
        }

        /// <inheritdoc />
        public Task<FlaxActorDetails> CreateColliderAsync(
            string parentId, string name, FlaxColliderRequest collider, CancellationToken cancellationToken = default)
        {
            Collider = collider;
            return Task.FromResult<FlaxActorDetails>(null!);
        }

        /// <inheritdoc />
        public Task<FlaxSpawnedPrefab> SpawnPrefabAsync(
            string prefabPath, string name, string? sceneId, string? parentId, FlaxActorTransform transform,
            CancellationToken cancellationToken = default)
        {
            Path = prefabPath;
            SceneId = sceneId;
            return Task.FromResult(new FlaxSpawnedPrefab(null!, "prefab-id"));
        }

        /// <inheritdoc />
        public Task<FlaxCreatedPrefab> CreatePrefabAsync(string actorId, string path, CancellationToken cancellationToken = default)
        {
            Path = path;
            return Task.FromResult(new FlaxCreatedPrefab(path, "prefab-id", actorId, true));
        }
    }
}
