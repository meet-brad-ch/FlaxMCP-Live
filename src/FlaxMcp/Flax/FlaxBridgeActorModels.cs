namespace FlaxMcp.Flax;

/// <summary>The actor after the removal of one of its scripts.</summary>
/// <param name="ActorId">The actor's id.</param>
/// <param name="RemovedType">The full type name of the removed script.</param>
/// <param name="Scripts">The full type names of the scripts that stay.</param>
public sealed record FlaxRemovedScript(string ActorId, string RemovedType, IReadOnlyList<string> Scripts);

/// <summary>The values of a collider to create.</summary>
/// <param name="Shape">"sphere", "capsule" or "mesh".</param>
/// <param name="Radius">The radius of a sphere or capsule, in world units (centimetres), above 0.</param>
/// <param name="Height">The height of a capsule between its two half spheres, in world units, 0 or more.</param>
/// <param name="CollisionDataId">The CollisionData asset id of a mesh collider.</param>
/// <param name="Center">The collider's center, local to the collider, or null for its origin.</param>
/// <param name="IsTrigger">The collider is a trigger.</param>
public sealed record FlaxColliderRequest(
    string Shape, double? Radius, double? Height, string? CollisionDataId, FlaxVector3? Center, bool IsTrigger);

/// <summary>A new linked instance of a prefab.</summary>
/// <param name="Actor">The instance's details.</param>
/// <param name="PrefabId">The id of the prefab that the instance links to.</param>
public sealed record FlaxSpawnedPrefab(FlaxActorDetails Actor, string PrefabId);

/// <summary>A new prefab of an actor.</summary>
/// <param name="Path">The prefab file's absolute path.</param>
/// <param name="PrefabId">The new prefab's id.</param>
/// <param name="ActorId">The actor that the prefab was made from.</param>
/// <param name="Linked">The actor links to the new prefab.</param>
public sealed record FlaxCreatedPrefab(string Path, string PrefabId, string ActorId, bool Linked);
