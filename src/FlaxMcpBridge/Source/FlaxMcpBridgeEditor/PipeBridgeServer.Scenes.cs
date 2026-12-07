using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FlaxEditor.Content;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The scene tools: create a scene file, unload a scene, and save a scene under a new path. None of them reaches the
/// editor's question about unsaved changes, which is a modal dialog that blocks every later request.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The longest wait for a new asset in the content database, in milliseconds.</summary>
    private const int ContentIndexTimeoutMilliseconds = 4000;

    /// <summary>The longest wait for a scene to unload or load, in milliseconds.</summary>
    private const int SceneChangeTimeoutMilliseconds = 3000;

    /// <summary>The time between two checks of a wait, in milliseconds.</summary>
    private const int ScenePollMilliseconds = 50;

    /// <summary>The extension of a scene asset.</summary>
    private const string SceneExtension = ".scene";

    /// <summary>Writes a new scene with a sun and a sky, and waits until the content database knows it.</summary>
    /// <param name="path">The new scene's path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <returns>The scene's path and id.</returns>
    /// <exception cref="ArgumentException">The path does not end in .scene, is outside Content, or a file is there.</exception>
    /// <exception cref="TimeoutException">The content database did not find the new file in time.</exception>
    private static async Task<object> CreateSceneAsync(string path)
    {
        string full = RequireNewAssetPath(path, SceneExtension);
        await InvokeOnUpdateAsync(() => WriteSceneFile(full));
        AssetItem item = await WaitForContentItemAsync(full);
        string sceneId = item.ID.ToString();
        return new { path = full, sceneId };
    }

    /// <summary>Checks a path for a new asset and makes it absolute.</summary>
    /// <param name="path">The path, absolute below Content or relative to Content.</param>
    /// <param name="extension">The asset's extension, for example ".scene".</param>
    /// <returns>The absolute path.</returns>
    /// <exception cref="ArgumentException">The path has another extension, is outside Content, or a file is there.</exception>
    private static string RequireNewAssetPath(string path, string extension)
    {
        string full = RequireBelowContent(path);
        if (!string.Equals(Path.GetExtension(full), extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The path '{path}' must end in {extension}.");
        }

        if (File.Exists(full))
        {
            throw new ArgumentException($"A file is at '{full}' already: choose a new path.");
        }

        return full;
    }

    /// <summary>Writes the scene file and asks the content database to look for it. Main thread only.</summary>
    /// <param name="full">The absolute path.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    private static object WriteSceneFile(string full)
    {
        CreateFolderOf(full);
        FlaxEditor.Editor editor = FlaxEditor.Editor.Instance;
        editor.Scene.CreateSceneFile(full);
        RefreshContentDatabase();
        return new object();
    }

    /// <summary>Creates the folder of a new asset file.</summary>
    /// <param name="full">The asset's absolute path.</param>
    private static void CreateFolderOf(string full)
    {
        string folder = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(folder);
    }

    /// <summary>Waits until the content database has an asset at a path.</summary>
    /// <param name="full">The absolute path.</param>
    /// <returns>The asset item.</returns>
    /// <exception cref="TimeoutException">The content database did not find the file in time.</exception>
    /// <exception cref="InvalidOperationException">The item at the path is not an asset.</exception>
    private static async Task<AssetItem> WaitForContentItemAsync(string full)
    {
        ContentItem found = await WaitForContentEntryAsync(full);
        if (found is not AssetItem item)
        {
            throw new InvalidOperationException($"The item at '{full}' is not an asset.");
        }

        return item;
    }

    /// <summary>Waits until the content database has an item (an asset or a folder) at a path.</summary>
    /// <param name="full">The absolute path.</param>
    /// <returns>The item.</returns>
    /// <exception cref="TimeoutException">The content database did not find the path in time.</exception>
    private static async Task<ContentItem> WaitForContentEntryAsync(string full)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < ContentIndexTimeoutMilliseconds)
        {
            object? found = await InvokeOnUpdateAsync(() => FlaxEditor.Editor.Instance.ContentDatabase.Find(full));
            if (found is ContentItem item)
            {
                return item;
            }

            await Task.Delay(ScenePollMilliseconds);
        }

        throw new TimeoutException($"The content database did not find '{full}' within {ContentIndexTimeoutMilliseconds} ms.");
    }

    /// <summary>Unloads a scene without the editor's question, and waits until it is gone.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <returns>The names of the scenes that stay open.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, the scene is not open, or it has unsaved changes.</exception>
    /// <exception cref="TimeoutException">The scene did not unload in time.</exception>
    private static async Task<object> UnloadSceneAsync(string sceneId)
    {
        Guid id = ParseSceneId(sceneId);
        await InvokeOnUpdateAsync(() => RequestUnloadScene(id));
        await WaitForSceneStateAsync(id, false);
        object open = await InvokeOnUpdateAsync(OpenScenes);
        return new { scenes = open };
    }

    /// <summary>Checks a scene and asks the editor to unload it. Main thread only.</summary>
    /// <param name="id">The scene's id.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, the scene is not open, or it has unsaved changes.</exception>
    private static object RequestUnloadScene(Guid id)
    {
        Scene scene = RequireOpenSceneForChange(id);
        if (FlaxEditor.Editor.Instance.Scene.IsEdited(scene))
        {
            throw new InvalidOperationException(
                $"The scene '{scene.Name}' has unsaved changes: save them with editor_save first.");
        }

        // The state's own unload: SceneModule.CloseScene would ask about every edited scene in a modal dialog.
        FlaxEditor.Editor.Instance.StateMachine.ChangingScenesState.UnloadScene(scene);
        return new object();
    }

    /// <summary>Saves a scene, writes a copy with a new id at a new path, and opens the copy in its place.</summary>
    /// <param name="sceneId">The scene's id.</param>
    /// <param name="path">The copy's path, absolute below Content or relative to Content, ending in .scene.</param>
    /// <returns>The copy's path and id, and the names of the open scenes.</returns>
    /// <exception cref="ArgumentException">The path is wrong (see <see cref="RequireNewAssetPath"/>).</exception>
    /// <exception cref="InvalidOperationException">The editor plays, or the scene is not open.</exception>
    /// <exception cref="IOException">The save or the copy failed.</exception>
    /// <exception cref="TimeoutException">A save, the copy's indexing, or a scene change did not end in time.</exception>
    private static async Task<object> SaveSceneAsAsync(string sceneId, string path)
    {
        Guid id = ParseSceneId(sceneId);
        string full = RequireNewAssetPath(path, SceneExtension);
        var scene = (Scene)await InvokeOnUpdateAsync(() => RequireOpenSceneForChange(id));
        await WaitForSceneSavesAsync(() => StartSaveScene(scene));
        Guid copyId = Guid.NewGuid();
        await InvokeOnUpdateAsync(() => WriteSceneCopy(scene, full, copyId));
        await WaitForContentItemAsync(full);
        // The copy has the actor ids of the original: the original unloads before the copy loads.
        await InvokeOnUpdateAsync(() => RequestUnloadScene(id));
        await WaitForSceneStateAsync(id, false);
        await InvokeOnUpdateAsync(() => LoadSceneAdditive(copyId));
        await WaitForSceneStateAsync(copyId, true);
        object open = await InvokeOnUpdateAsync(OpenScenes);
        string copySceneId = copyId.ToString();
        return new { path = full, sceneId = copySceneId, scenes = open };
    }

    /// <summary>Writes the copy of a saved scene with a new id. Main thread only.</summary>
    /// <param name="scene">The saved scene.</param>
    /// <param name="full">The copy's absolute path.</param>
    /// <param name="copyId">The copy's id.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    /// <exception cref="IOException">The copy failed.</exception>
    private static object WriteSceneCopy(Scene scene, string full, Guid copyId)
    {
        CreateFolderOf(full);
        FlaxEditor.Editor editor = FlaxEditor.Editor.Instance;
        // The editor's own copy of an asset (ContentDatabaseModule.Copy): the file with a new asset id.
        if (editor.ContentEditing.CloneAssetFile(scene.Path, full, copyId))
        {
            throw new IOException($"The editor could not copy '{scene.Path}' to '{full}'.");
        }

        RefreshContentDatabase();
        return new object();
    }

    /// <summary>Asks the editor to load a scene next to the open scenes. Main thread only.</summary>
    /// <param name="id">The scene's id.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    private static object LoadSceneAdditive(Guid id)
    {
        FlaxEditor.Editor.Instance.Scene.OpenScene(id, true);
        return new object();
    }

    /// <summary>The open scene with an id, checked for a change. Main thread only.</summary>
    /// <param name="id">The scene's id.</param>
    /// <returns>The scene.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, or no open scene has the id.</exception>
    private static Scene RequireOpenSceneForChange(Guid id)
    {
        if (FlaxEditor.Editor.IsPlayMode)
        {
            throw new InvalidOperationException("The editor is in play mode: stop it before changing the open scenes.");
        }

        Scene? scene = Level.FindScene(id);
        if (scene is null)
        {
            string open = string.Join(", ", Level.Scenes.Select(candidate => $"'{candidate.Name}' {candidate.ID}"));
            throw new InvalidOperationException($"No open scene has the id {id}. The open scenes: {open}.");
        }

        return scene;
    }

    /// <summary>Waits until a scene is loaded or unloaded.</summary>
    /// <param name="id">The scene's id.</param>
    /// <param name="loaded">True to wait for the load, false for the unload.</param>
    /// <exception cref="TimeoutException">The scene did not reach the state in time.</exception>
    private static async Task WaitForSceneStateAsync(Guid id, bool loaded)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < SceneChangeTimeoutMilliseconds)
        {
            bool isLoaded = (bool)await InvokeOnUpdateAsync(() => Level.FindScene(id) != null);
            if (isLoaded == loaded)
            {
                return;
            }

            await Task.Delay(ScenePollMilliseconds);
        }

        string state = loaded ? "load" : "unload";
        throw new TimeoutException($"The scene {id} did not {state} within {SceneChangeTimeoutMilliseconds} ms.");
    }

    /// <summary>The names and ids of the open scenes. Main thread only.</summary>
    /// <returns>An array of objects with name and sceneId.</returns>
    private static object OpenScenes()
    {
        object[] scenes = Level.Scenes.Select(BuildOpenScene).ToArray();
        return scenes;
    }

    /// <summary>The answer of one open scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <returns>An object with name and sceneId.</returns>
    private static object BuildOpenScene(Scene scene)
    {
        string sceneId = scene.ID.ToString();
        return new { name = scene.Name, sceneId };
    }

    /// <summary>Reads a scene id.</summary>
    /// <param name="sceneId">The id's text.</param>
    /// <returns>The id.</returns>
    /// <exception cref="ArgumentException">The text is not a GUID.</exception>
    private static Guid ParseSceneId(string sceneId)
    {
        if (!Guid.TryParse(sceneId, out Guid id))
        {
            throw new ArgumentException($"The scene id '{sceneId}' is not a valid GUID.");
        }

        return id;
    }
}
