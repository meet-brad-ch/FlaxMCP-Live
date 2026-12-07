namespace FlaxMcp.Flax;

/// <summary>The changes of the open scenes: create a scene file, load additively, unload, save as a copy.</summary>
public interface IFlaxSceneEditClient
{
    /// <summary>Writes a new scene with a sun and a sky.</summary>
    /// <param name="path">The path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The new scene's path and id.</returns>
    Task<FlaxCreatedScene> CreateSceneAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Loads a scene next to the open scenes.</summary>
    /// <param name="path">The scene asset path, absolute or relative to Content.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The loaded scene and the open scenes.</returns>
    Task<FlaxEditorOpenSceneResult> LoadSceneAdditiveAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Unloads an open scene.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The scenes that stay open.</returns>
    Task<FlaxOpenScenes> UnloadSceneAsync(string sceneId, CancellationToken cancellationToken = default);

    /// <summary>Saves a scene, writes a copy with a new id, and opens the copy in its place.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <param name="path">The copy's path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The copy and the open scenes.</returns>
    Task<FlaxSavedSceneCopy> SaveSceneAsAsync(string sceneId, string path, CancellationToken cancellationToken = default);
}

/// <summary>The scene change requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxSceneEditClient
{
    /// <inheritdoc />
    public Task<FlaxCreatedScene> CreateSceneAsync(string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxCreatedScene>(RequireHandshake(), "create_scene", new { path }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxEditorOpenSceneResult> LoadSceneAdditiveAsync(string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxEditorOpenSceneResult>(RequireHandshake(), "load_scene_additive", new { path }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxOpenScenes> UnloadSceneAsync(string sceneId, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxOpenScenes>(RequireHandshake(), "unload_scene", new { sceneId }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxSavedSceneCopy> SaveSceneAsAsync(string sceneId, string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxSavedSceneCopy>(RequireHandshake(), "save_scene_as", new { sceneId, path }, cancellationToken);
    }
}
