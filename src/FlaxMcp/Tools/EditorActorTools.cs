using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// The actor and prefab tools of the live editor: tags, script removal, colliders, prefab instances and new prefabs.
/// Each change of a scene records an Undo step, as the editor's own commands do.
/// </summary>
[McpServerToolType]
public sealed class EditorActorTools
{
    /// <summary>The extension of a prefab asset.</summary>
    private const string PrefabExtension = ".prefab";

    /// <summary>The bridge client that changes the actors.</summary>
    private readonly IFlaxActorEditClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Changes the actors through the bridge.</param>
    public EditorActorTools(IFlaxActorEditClient client)
    {
        _client = client;
    }

    /// <summary>Adds or removes one of the project's tags on an actor.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="tag">The tag's name.</param>
    /// <param name="action">"add" or "remove".</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The actor's details after the change.</returns>
    /// <exception cref="McpException">An argument is empty, or the action is not add or remove.</exception>
    [McpServerTool(Name = "editor_set_actor_tag", UseStructuredContent = true)]
    [Description(
        "Adds a tag to an actor or removes it, with an Undo step. The tag must be in the project's tag list " +
        "(Layers and Tags settings). An unknown tag fails and lists the project's tags. Adding a tag that the " +
        "actor has, or removing one that it lacks, fails."
    )]
    public Task<FlaxActorDetails> SetActorTagAsync(
        [Description("The actor's id.")] string actorId,
        [Description("The tag's name, as the project's tag list has it.")] string tag,
        [Description("add or remove.")] string action = "add",
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(actorId, nameof(actorId));
        string tagName = ToolArgumentChecks.RequireText(tag, nameof(tag));
        if (action != "add" && action != "remove")
        {
            throw new McpException($"action '{action}' must be add or remove.");
        }

        return _client.SetActorTagAsync(id, tagName, action, cancellationToken);
    }

    /// <summary>Removes an actor's script of a type.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="scriptType">The script's type name.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The actor's scripts after the removal.</returns>
    /// <exception cref="McpException">An argument is empty.</exception>
    [McpServerTool(Name = "editor_remove_script", UseStructuredContent = true)]
    [Description(
        "Removes the actor's script of the given type with the editor's own Undo step (editor_undo brings it back with " +
        "its values). Fails when the actor has no script of the type, and lists its scripts."
    )]
    public Task<FlaxRemovedScript> RemoveScriptAsync(
        [Description("The actor's id.")] string actorId,
        [Description("The script's type name, full or short (for example Game.Rotator or Rotator).")] string scriptType,
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(actorId, nameof(actorId));
        string type = ToolArgumentChecks.RequireText(scriptType, nameof(scriptType));
        return _client.RemoveScriptAsync(id, type, cancellationToken);
    }

    /// <summary>Creates a sphere, capsule or mesh collider under an actor.</summary>
    /// <param name="parentId">The parent actor's id.</param>
    /// <param name="name">The collider's name.</param>
    /// <param name="collider">The collider's shape and values.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The collider's details.</returns>
    /// <exception cref="McpException">The shape is unknown, or a value is missing or out of range.</exception>
    [McpServerTool(Name = "editor_create_collider", UseStructuredContent = true)]
    [Description(
        "Creates a SphereCollider, CapsuleCollider or MeshCollider as a child of the actor, at the actor's " +
        "transform, with an Undo step. The collider has these fields. shape: sphere, capsule or mesh. radius: " +
        "centimetres, above 0 (sphere, capsule). height: centimetres between the half spheres, 0 or more " +
        "(capsule). collisionDataId: a CollisionData asset id (mesh). center: {x, y, z}, local to the collider, " +
        "optional. isTrigger. For a box collider, use editor_create_box_collider."
    )]
    public Task<FlaxActorDetails> CreateColliderAsync(
        [Description("The parent actor's id.")] string parentId,
        [Description("The collider's name.")] string name,
        [Description("shape, radius, height, collisionDataId, center, isTrigger (see the tool's description).")]
        FlaxColliderRequest collider,
        CancellationToken cancellationToken = default)
    {
        string parent = ToolArgumentChecks.RequireText(parentId, nameof(parentId));
        string colliderName = ToolArgumentChecks.RequireText(name, nameof(name));
        CheckCollider(collider);
        return _client.CreateColliderAsync(parent, colliderName, collider, cancellationToken);
    }

    /// <summary>Spawns a linked instance of a prefab.</summary>
    /// <param name="prefabPath">The prefab asset path, absolute or relative to Content.</param>
    /// <param name="name">The instance's name.</param>
    /// <param name="sceneId">The scene, or null when a parent is given.</param>
    /// <param name="parentId">The parent actor, or null when a scene is given.</param>
    /// <param name="transform">The world transform: translation, orientation and scale.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The instance and the prefab's id.</returns>
    /// <exception cref="McpException">The path or the name is empty, or the path does not end in .prefab.</exception>
    [McpServerTool(Name = "editor_spawn_prefab", UseStructuredContent = true)]
    [Description(
        "Spawns a linked instance of a prefab at the world transform, with an Undo step, as a drop of the prefab " +
        "in the viewport does. Give one of sceneId and parentId: the instance goes into that scene or under that " +
        "parent. Returns the instance's details and the prefab's id."
    )]
    public Task<FlaxSpawnedPrefab> SpawnPrefabAsync(
        [Description("Prefab asset path, absolute or relative to Content/, ending in .prefab.")] string prefabPath,
        [Description("The instance's name.")] string name,
        string? sceneId,
        string? parentId,
        [Description("World transform {translation {x,y,z}, orientation {x,y,z,w}, scale {x,y,z}}.")]
        FlaxActorTransform transform,
        CancellationToken cancellationToken = default)
    {
        string path = ToolArgumentChecks.RequireAssetPath(prefabPath, PrefabExtension);
        string instanceName = ToolArgumentChecks.RequireText(name, nameof(name));
        return _client.SpawnPrefabAsync(path, instanceName, sceneId, parentId, transform, cancellationToken);
    }

    /// <summary>Writes a prefab of an actor and its children, and links the actor to it.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="path">The prefab's path, absolute below Content or relative to Content, ending in .prefab.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The new prefab.</returns>
    /// <exception cref="McpException">An argument is empty, or the path does not end in .prefab.</exception>
    [McpServerTool(Name = "editor_create_prefab", UseStructuredContent = true)]
    [Description(
        "Writes a prefab of the actor and its children at a new path below Content, ending in .prefab. Then " +
        "links the actor to the new prefab. Returns the prefab's path and id."
    )]
    public Task<FlaxCreatedPrefab> CreatePrefabAsync(
        [Description("The actor's id.")] string actorId,
        [Description("New prefab path below Content, for example Prefabs/Crate.prefab.")] string path,
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(actorId, nameof(actorId));
        string prefabPath = ToolArgumentChecks.RequireAssetPath(path, PrefabExtension);
        return _client.CreatePrefabAsync(id, prefabPath, cancellationToken);
    }


    /// <summary>Checks the values that the collider's shape needs.</summary>
    /// <param name="request">The collider's values.</param>
    /// <exception cref="McpException">The shape is unknown, or a value is missing or out of range.</exception>
    private static void CheckCollider(FlaxColliderRequest request)
    {
        bool isMesh = request.Shape == "mesh";
        bool isRound = request.Shape == "sphere" || request.Shape == "capsule";
        if (!isMesh && !isRound)
        {
            throw new McpException($"shape '{request.Shape}' must be sphere, capsule or mesh.");
        }

        if (isMesh)
        {
            ToolArgumentChecks.RequireText(request.CollisionDataId, "collisionDataId");
            return;
        }

        double radius = request.Radius ?? 0;
        ToolArgumentChecks.CheckPositive(radius, "radius");

        double height = request.Height ?? 0;
        ToolArgumentChecks.CheckFinite(height, "height");
        if (height < 0)
        {
            throw new McpException($"height {height} must be 0 or more.");
        }
    }
}
