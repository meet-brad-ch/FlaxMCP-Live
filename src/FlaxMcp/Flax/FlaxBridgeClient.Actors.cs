namespace FlaxMcp.Flax;

/// <summary>The actor and prefab changes: tags, script removal, colliders, prefab instances and new prefabs.</summary>
public interface IFlaxActorEditClient
{
    /// <summary>Adds or removes one of the project's tags on an actor.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="tag">The tag's name.</param>
    /// <param name="action">"add" or "remove".</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The actor's details after the change.</returns>
    Task<FlaxActorDetails> SetActorTagAsync(string actorId, string tag, string action, CancellationToken cancellationToken = default);

    /// <summary>Removes an actor's script of a type.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="scriptType">The script's type name.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The actor's scripts after the removal.</returns>
    Task<FlaxRemovedScript> RemoveScriptAsync(string actorId, string scriptType, CancellationToken cancellationToken = default);

    /// <summary>Creates a sphere, capsule or mesh collider under an actor.</summary>
    /// <param name="parentId">The parent actor's id.</param>
    /// <param name="name">The collider's name.</param>
    /// <param name="collider">The collider's values.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The collider's details.</returns>
    Task<FlaxActorDetails> CreateColliderAsync(
        string parentId, string name, FlaxColliderRequest collider, CancellationToken cancellationToken = default);

    /// <summary>Spawns a linked instance of a prefab.</summary>
    /// <param name="prefabPath">The prefab asset path, absolute or relative to Content.</param>
    /// <param name="name">The instance's name.</param>
    /// <param name="sceneId">The scene, or null when a parent is given.</param>
    /// <param name="parentId">The parent actor, or null when a scene is given.</param>
    /// <param name="transform">The instance's world transform.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The instance and the prefab's id.</returns>
    Task<FlaxSpawnedPrefab> SpawnPrefabAsync(
        string prefabPath, string name, string? sceneId, string? parentId, FlaxActorTransform transform,
        CancellationToken cancellationToken = default);

    /// <summary>Writes a prefab of an actor and its children, and links the actor to it.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="path">The prefab's path, absolute below Content or relative to Content, ending in .prefab.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The new prefab.</returns>
    Task<FlaxCreatedPrefab> CreatePrefabAsync(string actorId, string path, CancellationToken cancellationToken = default);
}

/// <summary>The actor and prefab requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxActorEditClient
{
    /// <inheritdoc />
    public Task<FlaxActorDetails> SetActorTagAsync(string actorId, string tag, string action, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxActorDetails>(RequireHandshake(), "set_actor_tag", new { actorId, tag, action }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxRemovedScript> RemoveScriptAsync(string actorId, string scriptType, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxRemovedScript>(RequireHandshake(), "remove_script", new { actorId, scriptType }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxActorDetails> CreateColliderAsync(
        string parentId, string name, FlaxColliderRequest collider, CancellationToken cancellationToken = default)
    {
        var parameters = new
        {
            parentId,
            name,
            shape = collider.Shape,
            radius = collider.Radius,
            height = collider.Height,
            collisionDataId = collider.CollisionDataId,
            center = collider.Center,
            isTrigger = collider.IsTrigger,
        };
        return CallAsync<FlaxActorDetails>(RequireHandshake(), "create_collider", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxSpawnedPrefab> SpawnPrefabAsync(
        string prefabPath, string name, string? sceneId, string? parentId, FlaxActorTransform transform,
        CancellationToken cancellationToken = default)
    {
        var parameters = new { prefabPath, name, sceneId, parentId, transform };
        return CallAsync<FlaxSpawnedPrefab>(RequireHandshake(), "spawn_prefab", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxCreatedPrefab> CreatePrefabAsync(string actorId, string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxCreatedPrefab>(RequireHandshake(), "create_prefab", new { actorId, path }, cancellationToken);
    }
}
