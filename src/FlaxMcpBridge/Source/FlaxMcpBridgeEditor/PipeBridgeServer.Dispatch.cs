using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace FlaxMcpBridge.Editor;

/// <summary>The dispatcher of the requests of the tools that release 1.2 added: profiles, editor control, scenes, actors.</summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>Answers the requests that DispatchLiveAsync does not know.</summary>
    /// <param name="method">The request method.</param>
    /// <param name="root">The request.</param>
    /// <returns>The task of the answer.</returns>
    /// <exception cref="InvalidOperationException">The method is unknown.</exception>
    private static async Task<object> DispatchToolsAsync(string method, JsonElement root)
    {
        object result = method switch
        {
            "load_scene_additive" => await OpenSceneAsync(RequireParam(root, "path"), true),
            "create_scene" => await CreateSceneAsync(RequireParam(root, "path")),
            "unload_scene" => await UnloadSceneAsync(RequireParam(root, "sceneId")),
            "save_scene_as" => await SaveSceneAsAsync(RequireParam(root, "sceneId"), RequireParam(root, "path")),
            "frame_stats" => await GetFrameStatsAsync(OptionalIntParam(root, "frames") ?? DefaultProfileFrames),
            "gpu_profile" => await GetGpuProfileAsync(
                OptionalIntParam(root, "frames") ?? DefaultProfileFrames, OptionalIntParam(root, "top") ?? DefaultProfileTop
            ),
            "undo" => await UndoAsync(),
            "redo" => await RedoAsync(),
            "get_viewport" => await GetViewportAsync(),
            "set_viewport" => await SetViewportAsync(root),
            "focus_actor" => await FocusActorAsync(RequireParam(root, "actorId")),
            "windows" => await ListWindowsAsync(),
            "select_window" => await SelectWindowAsync(RequireParam(root, "title")),
            "set_actor_tag" => await SetActorTagAsync(RequireParam(root, "actorId"), RequireParam(root, "tag"), RequireParam(root, "action")),
            "remove_script" => await RemoveScriptAsync(RequireParam(root, "actorId"), RequireParam(root, "scriptType")),
            "create_collider" => await CreateColliderAsync(RequireParam(root, "parentId"), RequireParam(root, "name"), root),
            "spawn_prefab" => await SpawnPrefabAsync(
                RequireParam(root, "prefabPath"), RequireParam(root, "name"), OptionalParam(root, "sceneId"),
                OptionalParam(root, "parentId"), RequireObjectParam(root, "transform")
            ),
            "create_prefab" => await CreatePrefabAsync(RequireParam(root, "actorId"), RequireParam(root, "path")),
            "create_folder" => await CreateFolderAsync(RequireParam(root, "path")),
            "move_content" => await MoveContentAsync(RequireParam(root, "path"), RequireParam(root, "newPath")),
            "delete_content" => await DeleteContentAsync(RequireParam(root, "path"), OptionalBoolParam(root, "recursive") ?? false),
            "import_assets" => await ImportAssetsAsync(root),
            "import_status" => await GetImportStatusAsync(RequireParam(root, "jobId")),
            "reimport" => await ReimportAsync(RequireParam(root, "path")),
            "raycast" => await RaycastAsync(root),
            "overlap" => await OverlapAsync(root),
            "terrain_info" => await GetTerrainInfoAsync(),
            "terrain_height" => await GetTerrainHeightAsync(root),
            _ => throw new InvalidOperationException($"Unknown method '{method}'"),
        };
        return result;
    }
}
