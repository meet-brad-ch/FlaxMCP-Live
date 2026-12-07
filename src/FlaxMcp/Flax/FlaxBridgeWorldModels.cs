namespace FlaxMcp.Flax;

/// <summary>The first hit of a ray, or that nothing was hit.</summary>
/// <param name="Hit">The ray hit a collider or terrain.</param>
/// <param name="Point">The hit point in world units, or null without a hit.</param>
/// <param name="Normal">The surface normal at the hit, or null without a hit.</param>
/// <param name="Distance">The distance from the ray's start, or null without a hit.</param>
/// <param name="ActorId">The hit collider's or terrain's id, or null without a hit.</param>
/// <param name="ActorName">The hit collider's or terrain's name, or null without a hit.</param>
public sealed record FlaxRaycastHit(
    bool Hit, FlaxVector3? Point, FlaxVector3? Normal, double? Distance, string? ActorId, string? ActorName);

/// <summary>An actor that overlaps a query sphere.</summary>
/// <param name="Id">The actor's id.</param>
/// <param name="Name">The actor's name.</param>
/// <param name="Type">The actor's class name, for example BoxCollider or Terrain.</param>
public sealed record FlaxOverlapActor(string Id, string Name, string Type);

/// <summary>The actors that overlap a query sphere.</summary>
/// <param name="Actors">The colliders and terrains.</param>
public sealed record FlaxOverlap(IReadOnlyList<FlaxOverlapActor> Actors);

/// <summary>A loaded terrain.</summary>
/// <param name="Id">The terrain's id.</param>
/// <param name="Name">The terrain's name.</param>
/// <param name="PatchCount">The number of patches.</param>
/// <param name="ChunkSize">The quads of a chunk along one side.</param>
/// <param name="LodCount">The number of LODs.</param>
/// <param name="HeightmapSize">The heightmap samples of a patch along one side.</param>
/// <param name="PatchSize">The size of a patch along one side, in world units.</param>
/// <param name="BoundsMin">The lower corner of the terrain's bounds.</param>
/// <param name="BoundsMax">The upper corner of the terrain's bounds.</param>
public sealed record FlaxTerrainInfo(
    string Id, string Name, int PatchCount, int ChunkSize, int LodCount, int HeightmapSize, double PatchSize,
    FlaxVector3 BoundsMin, FlaxVector3 BoundsMax);

/// <summary>The loaded terrains.</summary>
/// <param name="Terrains">The terrains.</param>
public sealed record FlaxTerrains(IReadOnlyList<FlaxTerrainInfo> Terrains);

/// <summary>The terrain's surface height at a point.</summary>
/// <param name="Height">The height, in world units.</param>
/// <param name="TerrainId">The terrain's id.</param>
/// <param name="TerrainName">The terrain's name.</param>
public sealed record FlaxTerrainHeight(double Height, string TerrainId, string TerrainName);
