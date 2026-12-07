using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The save of every open scene for editor_save. The editor queues a scene save and writes the file on a later frame,
/// so the answer waits for the engine's Level.SceneSaved event of each scene, which comes after the file is written.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The longest wait for the scene saves of one request, in milliseconds. Less than the request limit.</summary>
    private const int SceneSaveTimeoutMilliseconds = 4000;

    /// <summary>The scene saves that one request waits for. Main thread only, except <see cref="Done"/>.</summary>
    private sealed class SceneSaveWait
    {
        /// <summary>The ids of the scenes whose save has not reported yet.</summary>
        public readonly HashSet<Guid> Pending = new();

        /// <summary>The names of the scenes whose save failed.</summary>
        public readonly List<string> Failed = new();

        /// <summary>Completes when every scene's save has reported.</summary>
        public readonly TaskCompletionSource<bool> Done = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The number of scenes that the request saves.</summary>
        public int SceneCount = 0;

        /// <summary>Takes a scene's report of a written file.</summary>
        /// <param name="scene">The scene.</param>
        /// <param name="sceneId">The scene's id.</param>
        public void OnSaved(Scene scene, Guid sceneId)
        {
            Pending.Remove(sceneId);
            CompleteWhenAllReported();
        }

        /// <summary>Takes a scene's report of a failed save.</summary>
        /// <param name="scene">The scene.</param>
        /// <param name="sceneId">The scene's id.</param>
        public void OnError(Scene scene, Guid sceneId)
        {
            Pending.Remove(sceneId);
            string name = sceneId.ToString();
            if (scene != null)
            {
                name = scene.Name;
            }

            Failed.Add(name);
            CompleteWhenAllReported();
        }

        /// <summary>Completes <see cref="Done"/> when no scene is pending.</summary>
        public void CompleteWhenAllReported()
        {
            if (Pending.Count == 0)
            {
                Done.TrySetResult(true);
            }
        }
    }

    /// <summary>Saves every open scene and the other modified assets, and waits until each scene file is written.</summary>
    /// <returns>The answer: the main thread id, saved, and the number of scenes saved.</returns>
    /// <exception cref="InvalidOperationException">The editor is in play mode.</exception>
    /// <exception cref="IOException">The engine reported that a scene's save failed.</exception>
    /// <exception cref="TimeoutException">A scene's save did not report within the time limit.</exception>
    private static async Task<object> SaveAllScenesAsync()
    {
        SceneSaveWait wait = await WaitForSceneSavesAsync(StartSaveAll);
        return new { mainThreadId = Globals.MainThreadID, saved = true, savedScenes = wait.SceneCount };
    }

    /// <summary>Starts scene saves on the main thread and waits until each scene file is written.</summary>
    /// <param name="start">Starts the saves and returns their <see cref="SceneSaveWait"/>. Main thread.</param>
    /// <returns>The finished wait.</returns>
    /// <exception cref="IOException">The engine reported that a scene's save failed.</exception>
    /// <exception cref="TimeoutException">A scene's save did not report within the time limit.</exception>
    private static async Task<SceneSaveWait> WaitForSceneSavesAsync(Func<object> start)
    {
        var wait = (SceneSaveWait)await InvokeOnUpdateAsync(start);
        try
        {
            Task timeout = Task.Delay(SceneSaveTimeoutMilliseconds);
            Task finished = await Task.WhenAny(wait.Done.Task, timeout);
            if (finished != wait.Done.Task)
            {
                throw new TimeoutException(
                    $"The editor did not write all {wait.SceneCount} scenes within {SceneSaveTimeoutMilliseconds} ms.");
            }

            if (wait.Failed.Count > 0)
            {
                string failedNames = string.Join(", ", wait.Failed);
                throw new IOException($"The editor could not save the scenes: {failedNames}.");
            }

            return wait;
        }
        finally
        {
            await InvokeOnUpdateAsync(() => StopSaveWait(wait));
        }
    }

    /// <summary>Starts the save of one scene and records that its save must report. Main thread only.</summary>
    /// <param name="scene">The scene.</param>
    /// <returns>The <see cref="SceneSaveWait"/> of the save.</returns>
    /// <exception cref="InvalidOperationException">The editor is in play mode.</exception>
    private static object StartSaveScene(Scene scene)
    {
        FlaxEditor.Editor editor = FlaxEditor.Editor.Instance;
        if (FlaxEditor.Editor.IsPlayMode)
        {
            throw new InvalidOperationException(
                "The editor is in play mode: stop it before saving, or the play-time scene is written.");
        }

        var wait = new SceneSaveWait();
        editor.Scene.MarkSceneEdited(scene);
        wait.Pending.Add(scene.ID);
        wait.SceneCount = 1;
        editor.Scene.SaveScene(scene);

        // SaveScene only queues the save: the engine runs it after this main-thread callback returns.
        Level.SceneSaved += wait.OnSaved;
        Level.SceneSaveError += wait.OnError;
        return wait;
    }

    /// <summary>Starts the save of every open scene and records which saves must report. Main thread only.</summary>
    /// <returns>The <see cref="SceneSaveWait"/> of the request.</returns>
    /// <exception cref="InvalidOperationException">The editor is in play mode.</exception>
    private static object StartSaveAll()
    {
        FlaxEditor.Editor editor = FlaxEditor.Editor.Instance;
        if (FlaxEditor.Editor.IsPlayMode)
        {
            throw new InvalidOperationException(
                "The editor is in play mode: stop it before saving, or the play-time scene is written.");
        }

        var wait = new SceneSaveWait();
        foreach (Scene scene in Level.Scenes)
        {
            // Changes made through the API do not mark a scene as modified, and SaveAll skips unmodified scenes.
            editor.Scene.MarkSceneEdited(scene);
            wait.Pending.Add(scene.ID);
        }

        wait.SceneCount = wait.Pending.Count;
        editor.SaveAll();

        // SaveAll only queues the scene saves: the engine runs them after this main-thread callback returns.
        Level.SceneSaved += wait.OnSaved;
        Level.SceneSaveError += wait.OnError;
        wait.CompleteWhenAllReported();
        return wait;
    }

    /// <summary>Removes the wait's event handlers. Main thread only.</summary>
    /// <param name="wait">The wait.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    private static object StopSaveWait(SceneSaveWait wait)
    {
        Level.SceneSaved -= wait.OnSaved;
        Level.SceneSaveError -= wait.OnError;
        return new object();
    }
}
