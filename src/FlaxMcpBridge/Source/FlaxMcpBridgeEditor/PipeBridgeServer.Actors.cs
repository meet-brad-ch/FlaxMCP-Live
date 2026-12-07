using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using FlaxEditor;
using FlaxEditor.Content;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The actor and prefab tools: tags, script removal, sphere, capsule and mesh colliders, prefab instances and new
/// prefabs. Each change of a scene records an Undo step, as the editor's own commands do.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The extension of a prefab asset.</summary>
    private const string PrefabExtension = ".prefab";

    /// <summary>The editor's own undo action for added and removed scripts. Internal to the editor assembly.</summary>
    private const string ScriptActionTypeName = "FlaxEditor.Actions.AddRemoveScript";

    /// <summary>Adds or removes one of the project's tags on an actor.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="tag">The tag's name, as the project's tag list has it.</param>
    /// <param name="action">"add" or "remove".</param>
    /// <returns>The actor's details after the change.</returns>
    /// <exception cref="ArgumentException">The action is not add or remove.</exception>
    /// <exception cref="InvalidOperationException">The project has no such tag, or the actor has (add) or lacks (remove) it.</exception>
    private static Task<object> SetActorTagAsync(string actorId, string tag, string action)
    {
        bool add = action switch
        {
            "add" => true,
            "remove" => false,
            _ => throw new ArgumentException($"The tag action '{action}' must be add or remove."),
        };
        return InvokeOnUpdateAsync(() => SetActorTag(actorId, tag, add));
    }

    /// <summary>Adds or removes a tag with an Undo step. Main thread only.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="tagName">The tag's name.</param>
    /// <param name="add">True to add, false to remove.</param>
    /// <returns>The actor's details after the change.</returns>
    /// <exception cref="InvalidOperationException">The project has no such tag, or the actor has (add) or lacks (remove) it.</exception>
    private static object SetActorTag(string actorId, string tagName, bool add)
    {
        Actor actor = FindActor(actorId);
        if (!Tags.List.Contains(tagName))
        {
            string known = string.Join(", ", Tags.List.Select(name => $"'{name}'"));
            throw new InvalidOperationException($"The project has no tag '{tagName}'. Its tags: {known}.");
        }

        Tag tag = Tags.Get(tagName);
        bool has = actor.HasTag(tag);
        if (add == has)
        {
            string state = has ? "has" : "does not have";
            throw new InvalidOperationException($"The actor '{actor.Name}' {state} the tag '{tagName}' already.");
        }

        string actionName = add ? "Add tag" : "Remove tag";
        FlaxEditor.Editor.Instance.SceneEditing.Undo.RecordAction(actor, actionName, () =>
        {
            if (add)
            {
                actor.AddTag(tag);
            }
            else
            {
                actor.RemoveTag(tag);
            }

            MarkSceneEdited(actor);
        });
        return BuildActorDetails(actor);
    }

    /// <summary>The most editor updates that a script removal waits for the engine to destroy the script.</summary>
    private const int ScriptDestroyUpdates = 10;

    /// <summary>A script that the editor removes: its actor, its id and its type.</summary>
    private sealed class RemovedScript
    {
        /// <summary>The script's actor.</summary>
        public Actor Actor = null!;

        /// <summary>The removed script's id.</summary>
        public Guid ScriptId = Guid.Empty;

        /// <summary>The removed script's full type name.</summary>
        public string TypeName = "";
    }

    /// <summary>Removes an actor's script of a type with the editor's own Undo step, and waits until it is gone.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="scriptType">The script's type name.</param>
    /// <returns>The actor's id, the removed type and the scripts that stay.</returns>
    /// <exception cref="InvalidOperationException">The actor has no script of the type, or the script stayed.</exception>
    private static async Task<object> RemoveScriptAsync(string actorId, string scriptType)
    {
        var removed = (RemovedScript)await InvokeOnUpdateAsync(() => RemoveScript(actorId, scriptType));
        // The removal destroys the script with Object.Destroy, which the engine runs after the current update.
        for (int update = 0; update < ScriptDestroyUpdates; update++)
        {
            object? answer = await InvokeOnUpdateAsync(() => BuildRemovedScript(removed));
            if (answer is not null)
            {
                return answer;
            }
        }

        throw new InvalidOperationException(
            $"The {removed.TypeName} script was still on the actor {ScriptDestroyUpdates} editor updates after its removal.");
    }

    /// <summary>Removes the script with the editor's own Undo step. Main thread only.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="scriptType">The script's type name.</param>
    /// <returns>The <see cref="RemovedScript"/>.</returns>
    /// <exception cref="InvalidOperationException">The actor has no script of the type.</exception>
    private static object RemoveScript(string actorId, string scriptType)
    {
        Actor actor = FindActor(actorId);
        Type type = ResolveType(scriptType);
        Script? script = actor.Scripts.FirstOrDefault(candidate => candidate.GetType() == type);
        if (script is null)
        {
            string have = string.Join(", ", actor.Scripts.Select(candidate => candidate.GetType().FullName));
            throw new InvalidOperationException($"The actor '{actor.Name}' has no {type.FullName} script. Its scripts: {have}.");
        }

        var removed = new RemovedScript { Actor = actor, ScriptId = script.ID, TypeName = type.FullName ?? type.Name };
        IUndoAction action = CreateScriptAction("Remove", script);
        action.Do();
        FlaxEditor.Editor.Instance.Undo.AddAction(action);
        MarkSceneEdited(actor);
        return removed;
    }

    /// <summary>The answer of a script removal, once the script is gone. Main thread only.</summary>
    /// <param name="removed">The removed script.</param>
    /// <returns>The actor's id, the removed type and the scripts that stay; null while the script is still there.</returns>
    private static object? BuildRemovedScript(RemovedScript removed)
    {
        Script[] scripts = removed.Actor.Scripts;
        bool stillThere = scripts.Any(candidate => candidate.ID == removed.ScriptId);
        if (stillThere)
        {
            return null;
        }

        string actorId = removed.Actor.ID.ToString("D");
        string?[] names = scripts.Select(candidate => candidate.GetType().FullName).ToArray();
        return new { actorId, removedType = removed.TypeName, scripts = names };
    }

    /// <summary>
    /// Creates the editor's own undo action for a script: "Remove" for a script to remove, "Added" for a script that
    /// was just added. The action type is internal to the editor, so it is found by name.
    /// </summary>
    /// <param name="factory">The action's factory method: "Remove" or "Added".</param>
    /// <param name="script">The script.</param>
    /// <returns>The action. "Remove" has not run yet; call its Do.</returns>
    /// <exception cref="InvalidOperationException">The editor has no such action: its version changed the type.</exception>
    private static IUndoAction CreateScriptAction(string factory, Script script)
    {
        Type? actionType = typeof(FlaxEditor.Editor).Assembly.GetType(ScriptActionTypeName);
        MethodInfo? method = actionType?.GetMethod(factory, BindingFlags.Public | BindingFlags.Static, [typeof(Script)]);
        if (method is null)
        {
            throw new InvalidOperationException(
                $"The editor has no {ScriptActionTypeName}.{factory}(Script): this editor version changed its script undo.");
        }

        object? action = method.Invoke(null, [script]);
        return (IUndoAction)action!;
    }

    /// <summary>The values of a collider to create.</summary>
    private sealed class ColliderRequest
    {
        /// <summary>"sphere", "capsule" or "mesh".</summary>
        public string Shape = "";

        /// <summary>The collider's center, local to the collider.</summary>
        public Vector3 Center = Vector3.Zero;

        /// <summary>The radius of a sphere or capsule, in world units.</summary>
        public double? Radius = null;

        /// <summary>The height of a capsule between its two half spheres, in world units.</summary>
        public double? Height = null;

        /// <summary>The CollisionData asset id of a mesh collider.</summary>
        public string? CollisionDataId = null;

        /// <summary>The collider is a trigger.</summary>
        public bool IsTrigger = false;
    }

    /// <summary>Creates a sphere, capsule or mesh collider under an actor, with an Undo step.</summary>
    /// <param name="parentId">The parent actor's id.</param>
    /// <param name="name">The collider's name.</param>
    /// <param name="root">The request, with shape, center, radius, height, collisionDataId and isTrigger.</param>
    /// <returns>The collider's details.</returns>
    /// <exception cref="ArgumentException">The shape is unknown, or a size or the collision data is wrong.</exception>
    private static Task<object> CreateColliderAsync(string parentId, string name, JsonElement root)
    {
        ColliderRequest request = ReadColliderRequest(root);
        return InvokeOnUpdateAsync(() =>
        {
            ValidateActorName(name);
            Actor parent = ResolveDestination(null, parentId);
            Collider collider = BuildCollider(request);
            collider.Center = request.Center;
            collider.IsTrigger = request.IsTrigger;
            return SpawnActor(collider, name, parent, parent.Transform);
        });
    }

    /// <summary>Reads and checks the collider's values.</summary>
    /// <param name="root">The request.</param>
    /// <returns>The values.</returns>
    /// <exception cref="ArgumentException">The shape is unknown, or a size is not finite, the radius not above 0, or the height below 0.</exception>
    private static ColliderRequest ReadColliderRequest(JsonElement root)
    {
        string shape = RequireParam(root, "shape");
        double? radius = OptionalDoubleParam(root, "radius");
        double? height = OptionalDoubleParam(root, "height");
        string? collisionDataId = OptionalParam(root, "collisionDataId");
        bool isTrigger = OptionalBoolParam(root, "isTrigger") ?? false;
        var request = new ColliderRequest
        {
            Shape = shape,
            Radius = radius,
            Height = height,
            CollisionDataId = collisionDataId,
            IsTrigger = isTrigger,
        };
        JsonElement? center = OptionalObjectParam(root, "center");
        if (center is not null)
        {
            request.Center = ReadVector3(center.Value);
        }

        if (!IsFinite(request.Center))
        {
            throw new ArgumentException($"center {request.Center} is not finite.");
        }

        CheckColliderSize(request);
        return request;
    }

    /// <summary>Checks the shape and the sizes that the shape needs.</summary>
    /// <param name="request">The collider's values.</param>
    /// <exception cref="ArgumentException">The shape is unknown, or a size is missing, not finite, or out of range.</exception>
    private static void CheckColliderSize(ColliderRequest request)
    {
        if (request.Shape == "mesh")
        {
            return;
        }

        bool isSphere = request.Shape == "sphere";
        bool isCapsule = request.Shape == "capsule";
        if (!isSphere && !isCapsule)
        {
            throw new ArgumentException($"The collider shape '{request.Shape}' must be sphere, capsule or mesh.");
        }

        CheckColliderRadius(request);
        if (isCapsule)
        {
            CheckCapsuleHeight(request);
        }
    }

    /// <summary>Checks the radius of a sphere or capsule collider.</summary>
    /// <param name="request">The collider's values.</param>
    /// <exception cref="ArgumentException">The radius is missing, not finite, or not above 0.</exception>
    private static void CheckColliderRadius(ColliderRequest request)
    {
        double radius = request.Radius ?? double.NaN;
        bool radiusOk = double.IsFinite(radius) && radius > 0;
        if (!radiusOk)
        {
            throw new ArgumentException($"A {request.Shape} collider needs a radius above 0, not {request.Radius}.");
        }
    }

    /// <summary>Checks the height of a capsule collider; a missing height is 0.</summary>
    /// <param name="request">The collider's values.</param>
    /// <exception cref="ArgumentException">The height is not finite, or below 0.</exception>
    private static void CheckCapsuleHeight(ColliderRequest request)
    {
        double height = request.Height ?? 0;
        bool heightOk = double.IsFinite(height) && height >= 0;
        if (!heightOk)
        {
            throw new ArgumentException($"A capsule's height must be 0 or more, not {request.Height}.");
        }
    }

    /// <summary>Creates the collider actor of a shape. Main thread only.</summary>
    /// <param name="request">The checked values.</param>
    /// <returns>The collider, not yet in a scene.</returns>
    /// <exception cref="ArgumentException">A mesh collider has no collision data, or the data is not found.</exception>
    private static Collider BuildCollider(ColliderRequest request)
    {
        if (request.Shape == "mesh")
        {
            CollisionData data = RequireCollisionData(request.CollisionDataId);
            return new MeshCollider { CollisionData = data };
        }

        // CheckColliderSize has checked the radius of a sphere or capsule.
        float radius = (float)request.Radius!.Value;
        if (request.Shape == "sphere")
        {
            return new SphereCollider { Radius = radius };
        }

        double heightValue = request.Height ?? 0;
        float height = (float)heightValue;
        return new CapsuleCollider { Radius = radius, Height = height };
    }

    /// <summary>Loads the CollisionData asset of a mesh collider. Main thread only.</summary>
    /// <param name="collisionDataId">The asset's id.</param>
    /// <returns>The asset.</returns>
    /// <exception cref="ArgumentException">The id is missing or not a GUID, or no CollisionData asset has it.</exception>
    private static CollisionData RequireCollisionData(string? collisionDataId)
    {
        if (!Guid.TryParse(collisionDataId, out Guid id))
        {
            throw new ArgumentException($"A mesh collider needs a CollisionData asset id, not '{collisionDataId}'.");
        }

        CollisionData? data = Content.Load<CollisionData>(id);
        if (data is null)
        {
            throw new ArgumentException($"No CollisionData asset has the id {id}.");
        }

        return data;
    }

    /// <summary>Spawns a linked instance of a prefab, with an Undo step, as a drop of the prefab in the viewport does.</summary>
    /// <param name="prefabPath">The prefab asset path, absolute or relative to Content.</param>
    /// <param name="name">The instance's name.</param>
    /// <param name="sceneId">The scene to spawn in, or null when a parent is given.</param>
    /// <param name="parentId">The parent actor, or null when a scene is given.</param>
    /// <param name="transform">The instance's world transform.</param>
    /// <returns>The instance's details and the prefab's id.</returns>
    /// <exception cref="FileNotFoundException">No prefab asset is at the path.</exception>
    private static Task<object> SpawnPrefabAsync(
        string prefabPath, string name, string? sceneId, string? parentId, JsonElement transform)
    {
        return InvokeOnUpdateAsync(() =>
        {
            ValidateActorName(name);
            Actor destination = ResolveDestination(sceneId, parentId);
            Transform instanceTransform = ReadTransform(transform);
            string full = ContentPath(prefabPath);
            Prefab prefab = Content.Load<Prefab>(full) ?? throw new FileNotFoundException($"No prefab asset at '{full}'.");
            Actor instance = PrefabManager.SpawnPrefab(prefab, null);
            object details = SpawnActor(instance, name, destination, instanceTransform);
            string prefabId = instance.PrefabID.ToString("D");
            return new { actor = details, prefabId };
        });
    }

    /// <summary>Writes a prefab of an actor and its children, links the actor to it, and waits for the content database.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="path">The prefab's path, absolute below Content or relative to Content, ending in .prefab.</param>
    /// <returns>The prefab's path and id, the actor's id, and whether the actor links to the prefab.</returns>
    /// <exception cref="ArgumentException">The path is wrong (see <see cref="RequireNewAssetPath"/>).</exception>
    /// <exception cref="IOException">The engine could not write the prefab.</exception>
    /// <exception cref="TimeoutException">The content database did not find the prefab in time.</exception>
    private static async Task<object> CreatePrefabAsync(string actorId, string path)
    {
        string full = RequireNewAssetPath(path, PrefabExtension);
        var actor = (Actor)await InvokeOnUpdateAsync(() => WritePrefab(actorId, full));
        AssetItem item = await WaitForContentItemAsync(full);
        bool linked = (bool)await InvokeOnUpdateAsync(() => actor.HasPrefabLink && actor.PrefabID == item.ID);
        string prefabId = item.ID.ToString("D");
        string linkedActorId = actor.ID.ToString("D");
        return new { path = full, prefabId, actorId = linkedActorId, linked };
    }

    /// <summary>Writes the prefab and asks the content database to look for it. Main thread only.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="full">The prefab's absolute path.</param>
    /// <returns>The actor.</returns>
    /// <exception cref="IOException">The engine could not write the prefab.</exception>
    private static object WritePrefab(string actorId, string full)
    {
        Actor actor = FindActor(actorId);
        CreateFolderOf(full);
        if (PrefabManager.CreatePrefab(actor, full, true))
        {
            throw new IOException($"The engine could not write the prefab of '{actor.Name}' to '{full}'.");
        }

        RefreshContentDatabase();
        MarkSceneEdited(actor);
        return actor;
    }

    /// <summary>Reads an optional boolean parameter.</summary>
    /// <param name="root">The request.</param>
    /// <param name="name">The parameter's name.</param>
    /// <returns>The value, or null when the parameter is missing or null.</returns>
    /// <exception cref="ArgumentException">The parameter is not true or false.</exception>
    private static bool? OptionalBoolParam(JsonElement root, string name)
    {
        if (!TryGetOptionalParam(root, name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False)
        {
            throw new ArgumentException($"params.{name} must be true or false.");
        }

        return value.GetBoolean();
    }

    /// <summary>Makes a content path absolute: a relative path is relative to the project's Content folder.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The absolute path.</returns>
    private static string ContentPath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return path;
        }

        return Path.Combine(Globals.ProjectContentFolder, path);
    }
}
