using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The scene tools check their paths and ids and forward them to the bridge.</summary>
public sealed class EditorSceneToolsTests
{
    /// <summary>A scene path reaches the bridge as given.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateSceneAsync_ForwardsThePath()
    {
        var client = new StubSceneClient();
        var tool = new EditorSceneTools(client);

        FlaxCreatedScene created = await tool.CreateSceneAsync("Levels/Cave.scene", TestContext.Current.CancellationToken);

        Assert.Equal("Levels/Cave.scene", client.Path);
        Assert.Equal("new-id", created.SceneId);
    }

    /// <summary>A path without the .scene extension is refused before the bridge is called.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateSceneAsync_WithoutSceneExtension_Throws()
    {
        var client = new StubSceneClient();
        var tool = new EditorSceneTools(client);

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => tool.CreateSceneAsync("Levels/Cave.json", TestContext.Current.CancellationToken));

        Assert.Contains(".scene", error.Message, StringComparison.Ordinal);
        Assert.Null(client.Path);
    }

    /// <summary>An additive load sends the path.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task LoadSceneAdditiveAsync_ForwardsThePath()
    {
        var client = new StubSceneClient();
        var tool = new EditorSceneTools(client);

        await tool.LoadSceneAdditiveAsync("Levels/Cave.scene", TestContext.Current.CancellationToken);

        Assert.Equal("Levels/Cave.scene", client.Path);
    }

    /// <summary>An unload sends the trimmed id; an empty id is refused.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task UnloadSceneAsync_ForwardsTheSceneId()
    {
        var client = new StubSceneClient();
        var tool = new EditorSceneTools(client);

        await tool.UnloadSceneAsync(" abc ", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<McpException>(() => tool.UnloadSceneAsync("", TestContext.Current.CancellationToken));

        Assert.Equal("abc", client.SceneId);
    }

    /// <summary>A save-as sends the id and the path.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SaveSceneAsAsync_ForwardsTheIdAndPath()
    {
        var client = new StubSceneClient();
        var tool = new EditorSceneTools(client);

        await tool.SaveSceneAsAsync("abc", "Levels/CaveCopy.scene", TestContext.Current.CancellationToken);

        Assert.Equal("abc", client.SceneId);
        Assert.Equal("Levels/CaveCopy.scene", client.Path);
    }

    /// <summary>A scene client that records its requests.</summary>
    private sealed class StubSceneClient : IFlaxSceneEditClient
    {
        /// <summary>The path of the last request, or null before one.</summary>
        public string? Path { get; private set; }

        /// <summary>The scene id of the last request, or null before one.</summary>
        public string? SceneId { get; private set; }

        /// <inheritdoc />
        public Task<FlaxCreatedScene> CreateSceneAsync(string path, CancellationToken cancellationToken = default)
        {
            Path = path;
            return Task.FromResult(new FlaxCreatedScene(path, "new-id"));
        }

        /// <inheritdoc />
        public Task<FlaxEditorOpenSceneResult> LoadSceneAdditiveAsync(string path, CancellationToken cancellationToken = default)
        {
            Path = path;
            return Task.FromResult(new FlaxEditorOpenSceneResult(1, "id", "Cave", ["Main", "Cave"]));
        }

        /// <inheritdoc />
        public Task<FlaxOpenScenes> UnloadSceneAsync(string sceneId, CancellationToken cancellationToken = default)
        {
            SceneId = sceneId;
            return Task.FromResult(new FlaxOpenScenes([new FlaxOpenScene("Main", "main-id")]));
        }

        /// <inheritdoc />
        public Task<FlaxSavedSceneCopy> SaveSceneAsAsync(string sceneId, string path, CancellationToken cancellationToken = default)
        {
            SceneId = sceneId;
            Path = path;
            return Task.FromResult(new FlaxSavedSceneCopy(path, "copy-id", [new FlaxOpenScene("CaveCopy", "copy-id")]));
        }
    }
}
