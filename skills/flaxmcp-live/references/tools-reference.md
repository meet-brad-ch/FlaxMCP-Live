# FlaxMCP Tool Reference

Generated from a live `tools/list` on FlaxMCP-Live 1.2.0 (89 tools).
`editor_execute_csharp` is only present when `FLAX_ALLOW_CODE_EXECUTION=true`.

Regenerate with `scripts/dump_tools.py` after changing the server.

## Server

### `server_info`

Returns the FlaxMcp server name and version.

_No parameters._

### `flax_status`

Reports whether the configured project has a reachable Flax Editor bridge and returns its session metadata.

_No parameters._

## Project

### `project_info`

Reads the .flaxproj file: name, version, targets, references, and default scene.

_No parameters._

### `project_targets`

Parses the GameTarget/EditorTarget *.Build.cs files referenced from the .flaxproj: target class names and referenced modules.

_No parameters._

### `project_settings`

Reads Content/*.json and Content/Settings/*.json settings assets (Game, Graphics, Input, Physics, ...) as structured JSON.

_No parameters._

## Content

### `content_search`

Searches the Content/ index by partial path match, TypeName, and/or extension. Id/TypeName are null for files whose format isn't recognized or a .flax header that doesn't match the reverse-engineered layout (verified against Flax 1.12 and 1.13).

| Param | Type | Req | Notes |
|---|---|---|---|
| `query` | string? | - |  |
| `typeName` | string? | - |  |
| `extension` | string? | - |  |

### `content_asset_info`

Returns metadata (Id, TypeName, RelativePath, Extension) for the content asset with the given GUID.

| Param | Type | Req | Notes |
|---|---|---|---|
| `id` | string | yes |  |

### `content_resolve_guid`

Resolves a content asset GUID to its path relative to Content/.

| Param | Type | Req | Notes |
|---|---|---|---|
| `id` | string | yes |  |

### `content_material_details`

Returns typed values, texture references, UV tiling, and exposed parameters for a live surface Material asset.

| Param | Type | Req | Notes |
|---|---|---|---|
| `materialId` | string | yes | FlaxEngine.Material asset GUID from content_search. |

### `content_create_material`

Creates a surface Material asset through the live Flax Editor and saves it. relativePath is relative to Content/ and ends in .flax. The tool does not overwrite: it fails when an asset exists at that path. It creates missing folders. The editor does not record an Undo step. Texture ids are asset GUIDs of 32 hex digits: get them from content_search. normalTextureId must be a texture that is imported as a normal map. For glass, water or film, use content_create_material_transparent. For a variant of an existing material, use content_create_material_instance.

| Param | Type | Req | Notes |
|---|---|---|---|
| `relativePath` | string | yes | Destination path relative to Content/, ending in .flax. |
| `baseColor` | object{r, g, b, a} | yes | Uniform RGBA base color, with every component in the 0-1 range. |
| `roughness` | number | yes | Surface roughness in the 0-1 range. |
| `metallic` | number | yes | Surface metallic value in the 0-1 range. |
| `emissiveColor` | object? | - | Optional emissive RGBA color, with every component in the 0-1 range. |
| `baseColorTextureId` | string? | - | Optional FlaxEngine.Texture GUID used for base color. |
| `normalTextureId` | string? | - | Optional normal-map FlaxEngine.Texture GUID. |
| `uvTiling` | object? | - | Optional positive UV tiling applied to supplied textures. |

### `content_create_material_instance`

Creates a MaterialInstance asset from a live surface material and applies validated parameter overrides atomically.

| Param | Type | Req | Notes |
|---|---|---|---|
| `relativePath` | string | yes | Destination path relative to Content/, ending in .flax. |
| `baseMaterialId` | string | yes | Base FlaxEngine.Material GUID from content_search. |
| `parameters` | object | yes | Parameter overrides keyed by public parameter name. |

### `content_set_material_instance_parameter`

Sets one validated parameter override on an existing MaterialInstance and saves the asset.

| Param | Type | Req | Notes |
|---|---|---|---|
| `materialInstanceId` | string | yes | FlaxEngine.MaterialInstance asset GUID from content_search. |
| `parameterName` | string | yes | Existing public parameter name on the base material. |
| `value` | any | yes | Value matching the parameter's declared type. |

### `content_create_material_transparent`

Creates a transparent surface Material (blend mode Transparent, Lit) through the live Flax Editor, for glass, water or film. Opacity 0 is fully clear. Refraction is the material's Refraction input: 1 bends nothing. Flax applies it as a strong screen distortion. Even a value of 1.03 shrinks objects behind a bottle-sized surface to about 40 % of their width, as thick glass does. Use 1.0 for thin glass with something inside (a bottle with liquid). Use values above 1 only for a lens effect. The material traces screen-space reflections. Its four values are public parameters: BaseColor, Opacity, Roughness and Refraction. Thus content_create_material_instance makes variants of one material: a tint, frosted or thicker glass, water. Paths are relative to Content/ and must end in .flax. No asset may exist at the path.

| Param | Type | Req | Notes |
|---|---|---|---|
| `relativePath` | string | yes | Destination path relative to Content/, ending in .flax. |
| `baseColor` | object{r, g, b, a} | yes | Uniform RGBA base color, every component in 0..1. Near white for clear glass. |
| `opacity` | number | yes | Opacity in 0..1. 0 is fully clear, 1 is opaque. Clear glass: about 0.1 to 0.25. |
| `roughness` | number | yes | Surface roughness in 0..1. Polished glass: about 0.05. |
| `refraction` | number | - | Refraction input in 1..3. 1 bends nothing. Even 1.03 visibly shrinks what is behind the surface. (default: 1) |

### `content_create_folder`

Creates a folder below the project's Content folder in the live editor and returns when the editor's content database knows it. The path must be new.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | New folder path below Content, for example Textures/Rocks. |

### `content_move`

Moves or renames an asset or folder below Content through the editor's content database. The asset ids and the references stay. Both paths are below Content, with the file name and extension. The target must not exist, and its folder must exist.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | The item's path below Content, for example Materials/Rock.flax. |
| `newPath` | string | yes | The new path below Content, for example Materials/Old/Rock.flax. |

### `content_delete`

Deletes an asset or folder below Content through the editor's content database and returns when its file is gone. A folder with content needs recursive=true. The Content folder itself is refused. There is no undo.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | The item's path below Content. |
| `recursive` | boolean | - | Delete a folder that has content, with everything in it. (default: false) |

### `content_reimport`

Imports an asset again from its source file (a texture, model or audio file that changed) and returns a job id at once. editor_import_status gives the result. Fails when the asset has no source file or the file is missing.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | The asset's path below Content. |

## Scene (offline file parsing)

### `scene_list`

Lists scenes (.scene) and prefabs (.prefab) in the project's Content/ directory.

_No parameters._

### `scene_outline`

Reads the actor tree of a saved .scene or .prefab file on disk. The tree comes from the ParentID links, not from the file order. The scripts of an actor are in its Scripts list, not in its child nodes. Truncated is true when the tool reached the depth or node limit. The tool does not see unsaved changes. For the live tree in the running editor, use editor_scene_graph.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes |  |

### `scene_find_actor`

Searches the actors of a saved .scene or .prefab file on disk. Name matches a part of the actor name, TypeName matches the full type name, and both ignore case. The tool does not need the editor and does not see unsaved changes. It returns the first 100 matches. For the scenes in the running editor, use editor_find_actors.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes |  |
| `name` | string? | - |  |
| `typeName` | string? | - |  |

## Build (headless - refuses to run while the GUI editor is open; build_check_scripts works any time)

### `build_check_scripts`

Compiles the project's script modules, and those of the projects it references, outside the editor into a scratch folder. It uses the compiler arguments that Flax.Build last used and the current files of the modules. Returns passed, failed or unavailable (never built: Reason tells why), with structured errors and warnings (file, line, column, code) and the outcome of each module. It works while the editor is open, also during play mode. It changes nothing in the project. Use it to find compile errors fast. It does not load the change into the editor: for that, use editor_compile.

_No parameters._

### `build_compile_scripts`

Compiles the game scripts in a separate headless Flax Editor process, with a time limit of 2 minutes. Returns structured compiler errors (file, line, code, message) from the engine log. The tool fails when a Flax Editor is open on the project. With the editor open, use build_check_scripts to find errors, or editor_compile to compile and reload.

_No parameters._

### `build_generate_projects`

Runs FlaxEditor.exe -genprojectfiles to regenerate IDE project/solution files.

_No parameters._

### `build_game`

Starts a game build (-build <preset>.<target>, for example preset 'Development', target 'Windows') in the background and returns its job at once. A real build can take minutes. Follow the job with job_status or job_wait. The job's result is the build outcome.

| Param | Type | Req | Notes |
|---|---|---|---|
| `preset` | string | yes |  |
| `target` | string | yes |  |

### `build_clear_cache`

Runs FlaxEditor.exe -clearcache, and optionally -clearcooker too, to clear build caches.

| Param | Type | Req | Notes |
|---|---|---|---|
| `alsoClearCooker` | boolean | - |  (default: false) |

## Logs

### `logs_tail`

Returns the last N lines (default 200) of the project's most recent Logs/*.txt file, without running the editor.

| Param | Type | Req | Notes |
|---|---|---|---|
| `lines` | integer | - |  (default: 200) |

### `logs_errors`

Extracts lines tagged [Error] or [Warning] from the project's most recent Logs/*.txt file, without running the editor.

_No parameters._

### `logs_shader_errors`

Returns the shader and material compile errors of the project's newest Logs/*.txt file, without running the editor. It reports failed shader compiles with the compiler's lines (file, line, column, error code, message). It also reports material and particle graph errors, and shader caches that did not load. Returns the newest 100, oldest first, with the total count.

_No parameters._

## Editor - inspection (live)

### `editor_scene_graph`

Returns the live actor tree of every scene that is open in the running Flax Editor, with the unsaved changes. Truncated is true when the tree has more than 500 nodes or 32 levels. For a saved .scene or .prefab file without the editor, use scene_outline. To find actors by name or type, use editor_find_actors.

_No parameters._

### `editor_get_selection`

Returns the actors currently selected in the live Flax Editor.

_No parameters._

### `editor_actor_details`

Returns live identity, hierarchy, activation, layer, tags, world/local transforms, and scripts for one actor loaded in the Flax Editor.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | Actor GUID from editor_scene_graph or editor_get_selection. |

### `editor_static_model_details`

Returns the assigned model reference and live actor details for a loaded StaticModel actor.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | StaticModel actor GUID from editor_scene_graph. |

### `editor_box_collider_details`

Returns the local size, center, trigger mode, and actor details for a loaded BoxCollider.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | BoxCollider actor GUID from editor_scene_graph. |

### `editor_host_status`

Returns the state of the bridge host, the pipe server that outlives script reloads. The state holds its version and start time, the attached plugin generation, and the attach and detach counts. It also holds the editor's memory and garbage collections, and the count of old plugin load contexts that are still alive. Each of these contexts is a reload that leaks. collect=true runs a full garbage collection first, so that the count is a measurement. On a large heap, the collection takes long.

| Param | Type | Req | Notes |
|---|---|---|---|
| `collect` | boolean | - | Run a full garbage collection before counting the old plugin load contexts. (default: false) |

## Editor - profiling (live)

### `editor_frame_stats`

Samples the live editor's frames. Returns the mean and largest update, physics, CPU draw and GPU draw times. Also returns the draw calls and triangles of the last frame, and the process and GPU memory. The profile ends at the frame count or after 3 s, whichever comes first. An editor without focus draws about 15 frames a second. The engine profiler runs during the call, and the call then sets it back to its earlier state. Not available in headless mode.

| Param | Type | Req | Notes |
|---|---|---|---|
| `frames` | integer | - | Frames to sample, 1..300. (default: 30) |

### `editor_gpu_profile`

Samples the live editor's frames and returns the mean and largest GPU time of each render pass, slowest first. The list holds the render tasks one level below the frame, for example 'Render Frame' and 'GUI'. It also holds their passes two levels below the frame, for example 'Render Frame > Shadow Maps'. Also returns the frame's whole GPU time. The profile ends at the frame count or after 3 s, whichever comes first. The engine profiler runs during the call, and the call then sets it back to its earlier state. Not available in headless mode.

| Param | Type | Req | Notes |
|---|---|---|---|
| `frames` | integer | - | Frames to sample, 1..300. (default: 30) |
| `top` | integer | - | The number of slowest passes to return, 1..100. (default: 20) |

## Editor - control (live)

### `editor_undo`

Undoes the newest action of the editor's undo history, as Ctrl+Z does: an action of a person or of a live editor tool. Returns the undone action's name and the undo and redo counts after it. Fails when there is nothing to undo, and while the editor plays.

_No parameters._

### `editor_redo`

Redoes the newest undone action of the editor, as Ctrl+Y does. Returns the action's name and the undo and redo counts after it. Fails when there is nothing to redo, and while the editor plays.

_No parameters._

### `editor_get_viewport`

Returns the editor's Scene viewport view. The camera position is in world units (centimetres, double precision with large worlds). The yaw and pitch are in degrees. Also returns the unit view direction and the field of view.

_No parameters._

### `editor_set_viewport`

Moves the editor's Scene viewport camera. Each value is optional, and an omitted value stays. The position is in world units (centimetres). The yaw and pitch are in degrees. Yaw 0 looks along +Z. A pitch above 0 looks down, and a pitch below 0 looks up. A perspective view keeps the pitch within -88..88. Returns the new view. Use it to frame a view before editor_screenshot or editor_camera_screenshot.

| Param | Type | Req | Notes |
|---|---|---|---|
| `position` | object? | - | Camera position {x, y, z} in centimetres, or omit to keep it. |
| `yaw` | number? | - | Yaw in degrees, or omit to keep it. |
| `pitch` | number? | - | Pitch in degrees, -90..90, or omit to keep it. |

### `editor_focus_actor`

Moves the editor's Scene viewport camera so that it shows the actor, as the F key does for a selection. It selects the Scene tab first, because the camera moves only in the selected tab. Returns the view after the move.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id (from editor_scene_graph or editor_find_actors). |

### `editor_windows`

Lists the editor's windows. For each window: the title, the class name, and whether its tab is selected, whether it is hidden and whether it is docked. EditGameWindow is the Scene viewport, and GameWindow is the Game view. editor_screenshot needs the Scene window's tab selected.

_No parameters._

### `editor_select_window`

Shows the editor window with the given title and selects its tab. For example, select 'Scene' before editor_screenshot, or 'Game' to see the game view. The title must name exactly one window (see editor_windows). Otherwise the call fails and lists the titles.

| Param | Type | Req | Notes |
|---|---|---|---|
| `title` | string | yes | The window's title, as editor_windows lists it. |

## Editor - scenes (live)

### `editor_create_scene`

Writes a new scene file with a directional light (Sun) and a Sky, as the editor's New Scene does, and returns its path and id. The path is absolute below the project's Content folder or relative to it, ends in .scene, and must not exist. The scene is not opened: use editor_open_scene or editor_load_scene_additive.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | New scene path below Content, for example Levels/Cave.scene. |

### `editor_load_scene_additive`

Loads a scene next to the open scenes and returns after the scene loads. Unsaved changes in the open scenes stay. Fails when the scene is open already, and during play mode.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | Scene asset path, absolute or relative to Content/, ending in .scene. |

### `editor_unload_scene`

Unloads one open scene and returns the scenes that stay open. Fails when the scene has unsaved changes (save them with editor_save first), and during play mode.

| Param | Type | Req | Notes |
|---|---|---|---|
| `sceneId` | string | yes | The scene's id (from editor_scene_graph or editor_create_scene). |

### `editor_save_scene_as`

Saves an open scene and writes a copy with a new scene id at the new path. Then closes the original and opens the copy in its place. The original file keeps the saved state. The path must be new, below Content, ending in .scene. Refused during play mode.

| Param | Type | Req | Notes |
|---|---|---|---|
| `sceneId` | string | yes | The open scene's id. |
| `path` | string | yes | The copy's path below Content, for example Levels/CaveCopy.scene. |

## Editor - actors and prefabs (live)

### `editor_set_actor_tag`

Adds a tag to an actor or removes it, with an Undo step. The tag must be in the project's tag list (Layers and Tags settings). An unknown tag fails and lists the project's tags. Adding a tag that the actor has, or removing one that it lacks, fails.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id. |
| `tag` | string | yes | The tag's name, as the project's tag list has it. |
| `action` | string | - | add or remove. (default: "add") |

### `editor_remove_script`

Removes the actor's script of the given type with the editor's own Undo step (editor_undo brings it back with its values). Fails when the actor has no script of the type, and lists its scripts.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id. |
| `scriptType` | string | yes | The script's type name, full or short (for example Game.Rotator or Rotator). |

### `editor_create_collider`

Creates a SphereCollider, CapsuleCollider or MeshCollider as a child of the actor, at the actor's transform, with an Undo step. The collider has these fields. shape: sphere, capsule or mesh. radius: centimetres, above 0 (sphere, capsule). height: centimetres between the half spheres, 0 or more (capsule). collisionDataId: a CollisionData asset id (mesh). center: {x, y, z}, local to the collider, optional. isTrigger. For a box collider, use editor_create_box_collider.

| Param | Type | Req | Notes |
|---|---|---|---|
| `parentId` | string | yes | The parent actor's id. |
| `name` | string | yes | The collider's name. |
| `collider` | object{shape, radius, height, collisionDataId, center, isTrigger} | yes | shape, radius, height, collisionDataId, center, isTrigger (see the tool's description). |

### `editor_spawn_prefab`

Spawns a linked instance of a prefab at the world transform, with an Undo step, as a drop of the prefab in the viewport does. Give one of sceneId and parentId: the instance goes into that scene or under that parent. Returns the instance's details and the prefab's id.

| Param | Type | Req | Notes |
|---|---|---|---|
| `prefabPath` | string | yes | Prefab asset path, absolute or relative to Content/, ending in .prefab. |
| `name` | string | yes | The instance's name. |
| `sceneId` | string? | yes |  |
| `parentId` | string? | yes |  |
| `transform` | object{translation, orientation, scale} | yes | World transform {translation {x,y,z}, orientation {x,y,z,w}, scale {x,y,z}}. |

### `editor_create_prefab`

Writes a prefab of the actor and its children at a new path below Content, ending in .prefab. Then links the actor to the new prefab. Returns the prefab's path and id.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id. |
| `path` | string | yes | New prefab path below Content, for example Prefabs/Crate.prefab. |

## Editor - import (live)

### `editor_import_assets`

Starts the import of files (textures, models, audio and others) into a folder below Content and returns a job id at once. The import uses the editor's default import settings and shows no dialogs. Poll editor_import_status until done. The files must exist. The folder must exist (content_create_folder). textureType sets the type of the texture files: ColorRGB (the engine's default, no alpha), ColorRGBA (keeps alpha), NormalMap, GrayScale, HdrRGBA or HdrRGB. The color types are imported as sRGB. Files that are not textures keep their defaults.

| Param | Type | Req | Notes |
|---|---|---|---|
| `files` | array<string> | yes | Absolute paths of the files to import. |
| `folder` | string | yes | Target folder below Content, for example Textures. |
| `textureType` | string? | - | Texture type: ColorRGB, ColorRGBA, NormalMap, GrayScale, HdrRGBA or HdrRGB. Omit it for the defaults. |

### `editor_import_status`

Returns the state of an import job from editor_import_assets or content_reimport. done is true when every file has a result. Also returns the files still pending, and for each finished file its asset path and whether it failed. The editor's log (logs_errors) gives the reason of a failure. A script reload ends the jobs.

| Param | Type | Req | Notes |
|---|---|---|---|
| `jobId` | string | yes | The job id. |

## Editor - mutation (live)

### `editor_set_selection`

Replaces the live Flax Editor actor selection with the actors identified by GUID. Pass an empty list to clear the selection.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorIds` | array<string> | yes | Actor GUIDs from editor_scene_graph. |

### `editor_create_actor`

Creates an allowlisted EmptyActor or StaticModel in a loaded scene and returns its live details.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorType` | string | yes | Allowlisted actor type: EmptyActor or StaticModel. |
| `name` | string | yes |  |
| `sceneId` | string? | yes |  |
| `parentId` | string? | yes |  |
| `translation` | object{x, y, z} | yes |  |
| `orientation` | object{x, y, z, w} | yes |  |
| `scale` | object{x, y, z} | yes |  |

### `editor_duplicate_actor`

Duplicates a loaded actor, with its children and scripts, into a loaded scene or under a loaded parent actor. Returns the live details of the duplicate. Set exactly one of sceneId and parentId, and set the other to null. name is the name of the duplicate. Its children keep their names. translation, orientation and scale set the world transform of the duplicate. The source actor does not change. The editor records an Undo step. The scene stays unsaved until editor_save. To make a new actor of a type, use editor_create_actor. To move an actor to a different parent, use editor_reparent_actor.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes |  |
| `name` | string | yes |  |
| `sceneId` | string? | yes |  |
| `parentId` | string? | yes |  |
| `translation` | object{x, y, z} | yes |  |
| `orientation` | object{x, y, z, w} | yes |  |
| `scale` | object{x, y, z} | yes |  |

### `editor_modify_actor`

Replaces an existing live actor's world transform and returns its updated details. Use editor_actor_details first to preserve transform values that should not change.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | Actor GUID from editor_scene_graph or editor_get_selection. |
| `translation` | object{x, y, z} | yes | Replacement world-space translation. |
| `orientation` | object{x, y, z, w} | yes | Replacement world-space orientation quaternion. |
| `scale` | object{x, y, z} | yes | Replacement world-space scale. |

### `editor_rename_actor`

Renames a loaded actor through the editor Undo/Redo history and returns its updated details.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | Actor GUID from editor_scene_graph. |
| `name` | string | yes | New non-empty actor name. |

### `editor_reparent_actor`

Moves a loaded actor to another loaded parent or to a loaded scene root through Undo/Redo history. Set exactly one of sceneId or parentId and explicitly choose whether to preserve the world transform.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | Actor GUID from editor_scene_graph. |
| `sceneId` | string? | yes |  |
| `parentId` | string? | yes |  |
| `preserveWorldTransform` | boolean | yes |  |

### `editor_delete_actor`

Deletes a loaded actor through the editor's Undo/Redo history. Set deleteDescendants to true to delete its complete hierarchy. With false, an actor with children is refused.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | Actor GUID from editor_scene_graph. |
| `deleteDescendants` | boolean | yes |  |

### `editor_set_static_model`

Assigns an existing FlaxEngine.Model asset to a loaded StaticModel actor through Undo/Redo history. The bridge validates that modelId resolves to a compatible model before changing the scene.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | StaticModel actor GUID from editor_scene_graph. |
| `modelId` | string | yes | FlaxEngine.Model asset GUID from content_search. |

### `editor_set_static_model_material`

Assigns an existing FlaxEngine.MaterialBase asset to one slot of a loaded StaticModel through Undo/Redo history. The bridge validates the actor, slot, and material before changing the scene.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | StaticModel actor GUID from editor_scene_graph. |
| `slotIndex` | integer | yes | Zero-based material slot index from the assigned model. |
| `materialId` | string | yes | FlaxEngine.Material or MaterialInstance asset GUID from content_search. |

### `editor_create_box_collider`

Creates a BoxCollider under a loaded parent actor and returns its effective properties.

| Param | Type | Req | Notes |
|---|---|---|---|
| `parentId` | string | yes | Loaded parent actor GUID from editor_scene_graph. |
| `name` | string | yes |  |
| `size` | object{x, y, z} | yes | Positive collider dimensions in local space. |
| `center` | object{x, y, z} | yes | Collider center offset in local space. |
| `isTrigger` | boolean | yes |  |

### `editor_set_box_collider`

Updates a loaded BoxCollider's local size, center, and trigger mode through Undo/Redo history.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | BoxCollider actor GUID from editor_scene_graph. |
| `size` | object{x, y, z} | yes | Positive collider dimensions in local space. |
| `center` | object{x, y, z} | yes | Collider center offset in local space. |
| `isTrigger` | boolean | yes |  |

### `editor_save`

Saves every open scene and all modified content assets in the live Flax Editor. The save includes changes made through the API, which the editor does not mark as modified. Refused during play mode: a save then would write the play-time scene, with the actors and scripts created at run time.

_No parameters._

## Editor - session (live)

### `editor_compile`

Compiles the project's scripts and returns after the editor reloads and settles. First, the tool compiles the scripts outside the editor with the compiler arguments that Flax.Build last used (build_check_scripts). Errors come back at once, structured (file, line, column, code), and the editor does not change. After a clean check, the tool stops play mode and the editor compiles. The outcome is reloaded, unchanged or failed (build tool lines in BuildErrors). Check tells how the check went: passed, failed, or unavailable with the reason. Use this tool when the editor is open. With no editor, use build_compile_scripts. To find errors without a change in the editor, use build_check_scripts.

_No parameters._

### `editor_open_scene`

Opens a scene in the live Flax Editor and returns after the scene loads. The path is absolute or relative to the project's Content folder (for example Scenes/Main.scene). It replaces the open scenes. Refused during play mode, and while an open scene has unsaved changes (save them, or use editor_load_scene_additive).

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | Scene asset path, absolute or relative to Content/, ending in .scene. |

### `editor_play_mode`

Controls play mode in the live Flax Editor. Action must be start, stop, pause, or resume. Returns after the editor reaches the requested state, within 30 seconds, so that a heavy scene can load.

| Param | Type | Req | Notes |
|---|---|---|---|
| `action` | string | yes | Play mode action: start, stop, pause, or resume. |

### `editor_screenshot`

Captures the Scene viewport of the running Flax Editor to a PNG file. The Scene tab must be visible: the capture fails when another tab covers it. The output folder must exist. The capture is not available in headless mode. To render from a camera without the Scene tab, use editor_camera_screenshot.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | Absolute or current-working-directory-relative output path ending in .png. |

### `editor_camera_screenshot`

Renders a camera into its own render target and saves a PNG. It does not read an editor window, so it works with the editor covered, small or minimised, in play mode and in edit mode. Camera: the given Camera actor. Without one: the main camera in play mode, else the editor viewport's view. The picture shows the 3D scene with the game's post effects, without editor or screen-space UI. Not available in headless mode. Replaces an existing file. Read the PNG to see it.

| Param | Type | Req | Notes |
|---|---|---|---|
| `path` | string | yes | Absolute or current-working-directory-relative output path ending in .png. The folder must exist. |
| `width` | integer | - | Picture width in pixels, 16..8192. (default: 1920) |
| `height` | integer | - | Picture height in pixels, 16..8192. (default: 1080) |
| `cameraId` | string? | - | A Camera actor's id (from editor_scene_graph or editor_find_actors). Empty: the main camera in play mode, else the editor viewport's view. |
| `warmUpFrames` | integer | - | Frames the camera renders before the capture, 1..60, so that auto exposure settles. (default: 8) |

### `editor_execute_csharp`

DANGER: Compiles and executes arbitrary C# with the Flax Editor process's full machine permissions. The code is the body of a static method, runs on the editor main thread, and must return a JSON-serializable value.

| Param | Type | Req | Notes |
|---|---|---|---|
| `code` | string | yes | C# method body, for example: return FlaxEngine.Globals.EngineBuildNumber; |

## Editor - live objects (typed, instead of snippets)

### `editor_find_actors`

Finds actors in the scenes that are open in the running editor (the play-time scene during play), with the unsaved changes. The filters are name, actor type and script type. All are optional, and they combine. Types match by full or short name. Returns id, name, type, path from the scene and the types of the scripts. Truncated is true when more than the limit matched. For a saved .scene or .prefab file without the editor, use scene_find_actor. For the full tree, use editor_scene_graph.

| Param | Type | Req | Notes |
|---|---|---|---|
| `nameContains` | string? | - | Part of the actor's name, case-insensitive. |
| `actorType` | string? | - | The actor's type, e.g. StaticModel or FlaxEngine.Camera. |
| `scriptType` | string? | - | A script type the actor has, e.g. PlayerController. |
| `limit` | integer | - | At most this many, 1 to 500. (default: 50) |

### `editor_get_member`

Reads a field or property of an actor, or of one of its scripts, by a dotted path (e.g. Clock.Steps). Private members count. Unknown names list the members that exist.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id (editor_find_actors, editor_scene_graph). |
| `member` | string | yes | The member path, e.g. Score or Clock.Steps. |
| `scriptType` | string? | - | Read from the actor's script of this type instead of the actor. |

### `editor_set_member`

Writes a field or property of an actor, or of one of its scripts, by a dotted path. The tool writes back each struct on the path. The value is JSON in the member's shape (a number, true, "text", an enum name, {"X":1,"Y":2,"Z":3}). In edit mode, the write goes through the editor's undo and marks the scene edited, so editor_save keeps it. In play mode, the value lasts until play ends. Returns the value read back.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id. |
| `member` | string | yes | The member path, e.g. Enabled or Settings.Speed. |
| `value` | any | yes | The new value as JSON. |
| `scriptType` | string? | - | Write to the actor's script of this type instead of the actor. |

### `editor_invoke_method`

Calls a method on the editor's main thread. The method is an instance method of an actor or of one of its scripts (actorId, scriptType). Or it is a static method of a type (typeName). Arguments are a JSON array, converted to the parameter types. The tool calls the overload that has that many parameters and accepts them. Runs any code the method runs, with the editor's permissions: present only when code execution is allowed.

| Param | Type | Req | Notes |
|---|---|---|---|
| `method` | string | yes | The method's name. |
| `args` | any | - | The arguments as a JSON array, e.g. [] or [2, "fast"]. |
| `actorId` | string? | - | The actor whose (or whose script's) instance method to call. |
| `scriptType` | string? | - | Call the method on the actor's script of this type. |
| `typeName` | string? | - | For a static method: the type's full or short name. |

### `editor_add_script`

Adds a script of a type to an actor. Does nothing when the actor has one already. In edit mode, it marks the scene edited, so editor_save keeps the script. The tool finds the type by its full or short name in the loaded assemblies.

| Param | Type | Req | Notes |
|---|---|---|---|
| `actorId` | string | yes | The actor's id. |
| `scriptType` | string | yes | The script type, e.g. Game.Testing.TestDriver. |
| `orderInParent` | integer? | - | The script's place among the actor's scripts. |

## Events (the editor's recorded events)

### `editor_events`

Returns the editor's recorded events after a sequence number, oldest first. The kinds are: log, exception, compile_begin, compile_succeeded, compile_failed, reload_begin, reload_end, play_begin, play_end, scene_loaded, scene_load_error, scene_saved, scene_save_error, scene_unloaded. log holds managed log lines only. The engine's native lines, such as compiler output, stay in the log file. The bridge host keeps the last 4096 events across script reloads. Truncated is true when the host overwrote some events after sinceSeq. A new HostStartedUtc means that the editor restarted and the sequence began again.

| Param | Type | Req | Notes |
|---|---|---|---|
| `sinceSeq` | integer | - | Only events after this sequence number (LastSeq of an earlier call). Use 0 for all held events. (default: 0) |
| `kinds` | array? | - | Only these kinds. Omit it for all kinds. |
| `limit` | integer | - | At most this many events, 1 to 500. (default: 100) |
| `waitSeconds` | number | - | When none match yet, wait up to this long for one, 0 to 2 seconds. (default: 0) |

### `editor_wait_for`

Waits for the first editor event of a kind (see editor_events), optionally with a text, and returns it. Without sinceSeq, it waits for an event after the call. With sinceSeq, an event recorded after that number also counts. A timeout is a result (TimedOut true), not an error. Example: start play with editor_play_mode, then call editor_wait_for kind=log textContains="[Test]" to read a game's answer.

| Param | Type | Req | Notes |
|---|---|---|---|
| `kind` | string | yes | The event kind, e.g. play_begin, reload_end, log. |
| `textContains` | string? | - | Only an event whose text contains this (ordinal). |
| `sinceSeq` | integer? | - | Count the events after this sequence number. Omit it to wait for a new event. |
| `timeoutSeconds` | number | - | How long to wait, up to 600 seconds. (default: 30) |

## Jobs (long operations)

### `editor_job_start`

Starts a long editor operation as a job and returns at once. The kinds are compile (compile the scripts and wait until the editor reloads and settles), play_start, play_stop, play_pause, play_resume and open_scene (path). Editor jobs run one at a time. A second job while one runs fails with job_conflict, which names the running job. Follow the job with job_wait or job_status. Its result is the result of editor_compile, editor_play_mode or editor_open_scene. Use this tool instead of those tools when the client must not wait, or when it does other work and then checks the job.

| Param | Type | Req | Notes |
|---|---|---|---|
| `kind` | string | yes | compile, play_start, play_stop, play_pause, play_resume or open_scene. |
| `path` | string? | - | For open_scene: the scene path, absolute or relative to Content/. |

### `job_status`

Returns a job's state: running, succeeded (with its result), failed or canceled (with the reason), and its latest progress message. Jobs come from editor_job_start, build_game, and the editor tools that run as jobs.

| Param | Type | Req | Notes |
|---|---|---|---|
| `jobId` | string | yes | The job id, e.g. job-7. |

### `job_wait`

Waits for a job to end, up to the timeout, sending its progress messages as progress notifications, and returns its state. A timeout is a result (Status running), not an error.

| Param | Type | Req | Notes |
|---|---|---|---|
| `jobId` | string | yes | The job id, e.g. job-7. |
| `timeoutSeconds` | number | - | How long to wait, up to 1800 seconds. (default: 60) |

## Game commands (registered by the game)

### `game_commands`

Lists the commands the game registered with the bridge (FlaxMcpBridge.GameCommands.Register): name, description and the type that registered it. Game scripts usually register while enabled, so the list in play mode can differ from the one in edit mode.

_No parameters._

### `game_command`

Runs a registered game command on the editor's main thread and returns its text result. Errors: unknown_command (lists the registered names), command_failed (the handler's exception type and message).

| Param | Type | Req | Notes |
|---|---|---|---|
| `name` | string | yes | The command name, as game_commands lists it. |
| `args` | string | - | The argument string the command's description asks for. (default: "") |

## Editor - world queries (live)

### `editor_raycast`

Casts a ray in the live editor's physics scene, in edit mode or play mode. Returns the first hit: point, normal, distance, and the hit collider or terrain. Without a hit, returns hit=false. World units are centimetres. The direction does not have to be unit length. Use it to put an object on the ground or to check a line of sight.

| Param | Type | Req | Notes |
|---|---|---|---|
| `origin` | object{x, y, z} | yes | Ray start {x, y, z}. |
| `direction` | object{x, y, z} | yes | Ray direction {x, y, z}, not zero. For example, {0, -1, 0} points down. |
| `maxDistance` | number? | - | Ray length in centimetres, above 0. Omit it for 10 km. |
| `hitTriggers` | boolean | - | Hit trigger colliders too. (default: false) |

### `editor_overlap`

Returns the colliders and terrains that overlap a sphere in the live editor's physics scene: id, name and class. Use it to check that a place is free before an object goes there.

| Param | Type | Req | Notes |
|---|---|---|---|
| `center` | object{x, y, z} | yes | Sphere center {x, y, z}. |
| `radius` | number | yes | Sphere radius in centimetres, above 0. |
| `hitTriggers` | boolean | - | Find trigger colliders too. (default: false) |

### `editor_terrain_info`

Lists the terrains of the open scenes. For each terrain: id, name, patch count, chunk size, LOD count, the heightmap size and size of a patch, and the bounds in world units.

_No parameters._

### `editor_terrain_height`

Returns the surface height of the open scenes' terrains at world x, z (centimetres, large-world doubles). The height comes from the terrains' own collision, so other colliders above the ground do not change it. Fails outside the terrains and over a hole.

| Param | Type | Req | Notes |
|---|---|---|---|
| `x` | number | yes | World x in centimetres. |
| `z` | number | yes | World z in centimetres. |

## Batch

### `batch_execute`

Calls several tools in order in one request and returns each result. It stops at the first failure. Each call is {tool, arguments}. A batch can call only the tools that this server lists, so read-only mode and the code-execution gate stay in force. A batch cannot call batch_execute itself, and it holds at most 50 calls. The tool checks every tool name before the first call runs.

| Param | Type | Req | Notes |
|---|---|---|---|
| `calls` | array<object{tool, arguments}> | yes | The calls: [{tool, arguments}], in order. |
