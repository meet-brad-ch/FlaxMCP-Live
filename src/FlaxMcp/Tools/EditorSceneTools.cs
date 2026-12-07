using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// The changes of the live editor's open scenes. None of them reaches the editor's question about unsaved changes:
/// that question is a modal dialog that blocks every later request.
/// </summary>
[McpServerToolType]
public sealed class EditorSceneTools
{
    /// <summary>The extension of a scene asset.</summary>
    private const string SceneExtension = ".scene";

    /// <summary>The bridge client that changes the scenes.</summary>
    private readonly IFlaxSceneEditClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Changes the scenes through the bridge.</param>
    public EditorSceneTools(IFlaxSceneEditClient client)
    {
        _client = client;
    }

    /// <summary>Writes a new scene with a sun and a sky.</summary>
    /// <param name="path">The path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The new scene's path and id.</returns>
    /// <exception cref="McpException">The path is empty or does not end in .scene.</exception>
    [McpServerTool(Name = "editor_create_scene", UseStructuredContent = true)]
    [Description(
        "Writes a new scene file with a directional light (Sun) and a Sky, as the editor's New Scene does, and returns " +
        "its path and id. The path is absolute below the project's Content folder or relative to it, ends in .scene, " +
        "and must not exist. The scene is not opened: use editor_open_scene or editor_load_scene_additive."
    )]
    public Task<FlaxCreatedScene> CreateSceneAsync(
        [Description("New scene path below Content, for example Levels/Cave.scene.")] string path,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.RequireAssetPath(path, SceneExtension);
        return _client.CreateSceneAsync(path, cancellationToken);
    }

    /// <summary>Loads a scene next to the open scenes.</summary>
    /// <param name="path">The scene asset path, absolute or relative to Content.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The loaded scene and the open scenes.</returns>
    /// <exception cref="McpException">The path is empty or does not end in .scene.</exception>
    [McpServerTool(Name = "editor_load_scene_additive", UseStructuredContent = true)]
    [Description(
        "Loads a scene next to the open scenes and returns after the scene loads. Unsaved changes in the open " +
        "scenes stay. Fails when the scene is open already, and during play mode."
    )]
    public Task<FlaxEditorOpenSceneResult> LoadSceneAdditiveAsync(
        [Description("Scene asset path, absolute or relative to Content/, ending in .scene.")] string path,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.RequireAssetPath(path, SceneExtension);
        return _client.LoadSceneAdditiveAsync(path, cancellationToken);
    }

    /// <summary>Unloads an open scene.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The scenes that stay open.</returns>
    /// <exception cref="McpException">The scene id is empty.</exception>
    [McpServerTool(Name = "editor_unload_scene", UseStructuredContent = true)]
    [Description(
        "Unloads one open scene and returns the scenes that stay open. Fails when the scene has unsaved changes (save " +
        "them with editor_save first), and during play mode."
    )]
    public Task<FlaxOpenScenes> UnloadSceneAsync(
        [Description("The scene's id (from editor_scene_graph or editor_create_scene).")] string sceneId,
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(sceneId, nameof(sceneId));
        return _client.UnloadSceneAsync(id, cancellationToken);
    }

    /// <summary>Saves a scene, writes a copy with a new id, and opens the copy in its place.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <param name="path">The copy's path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The copy and the open scenes.</returns>
    /// <exception cref="McpException">The id or the path is empty, or the path does not end in .scene.</exception>
    [McpServerTool(Name = "editor_save_scene_as", UseStructuredContent = true)]
    [Description(
        "Saves an open scene and writes a copy with a new scene id at the new path. Then closes the original and " +
        "opens the copy in its place. The original file keeps the saved state. The path must be new, below " +
        "Content, ending in .scene. Refused during play mode."
    )]
    public Task<FlaxSavedSceneCopy> SaveSceneAsAsync(
        [Description("The open scene's id.")] string sceneId,
        [Description("The copy's path below Content, for example Levels/CaveCopy.scene.")] string path,
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(sceneId, nameof(sceneId));
        ToolArgumentChecks.RequireAssetPath(path, SceneExtension);
        return _client.SaveSceneAsAsync(id, path, cancellationToken);
    }
}
