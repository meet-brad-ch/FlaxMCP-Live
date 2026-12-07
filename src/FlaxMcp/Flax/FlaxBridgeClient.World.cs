namespace FlaxMcp.Flax;

/// <summary>The world queries in the editor's physics scene: a ray, a sphere overlap, the terrains and their height.</summary>
public interface IFlaxWorldClient
{
    /// <summary>Casts a ray.</summary>
    /// <param name="origin">The ray's start.</param>
    /// <param name="direction">The ray's direction, not zero.</param>
    /// <param name="maxDistance">The ray's length, or null for 10 km.</param>
    /// <param name="hitTriggers">Hit trigger colliders too.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The first hit, or that nothing was hit.</returns>
    Task<FlaxRaycastHit> RaycastAsync(
        FlaxVector3 origin, FlaxVector3 direction, double? maxDistance, bool hitTriggers, CancellationToken cancellationToken = default);

    /// <summary>Finds the colliders and terrains that overlap a sphere.</summary>
    /// <param name="center">The sphere's center.</param>
    /// <param name="radius">The sphere's radius, above 0.</param>
    /// <param name="hitTriggers">Find trigger colliders too.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The actors.</returns>
    Task<FlaxOverlap> OverlapAsync(FlaxVector3 center, double radius, bool hitTriggers, CancellationToken cancellationToken = default);

    /// <summary>Lists the loaded terrains.</summary>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The terrains.</returns>
    Task<FlaxTerrains> GetTerrainInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the terrain's surface height at a point.</summary>
    /// <param name="x">The point's x.</param>
    /// <param name="z">The point's z.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The height and the terrain.</returns>
    Task<FlaxTerrainHeight> GetTerrainHeightAsync(double x, double z, CancellationToken cancellationToken = default);
}

/// <summary>The world query requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxWorldClient
{
    /// <inheritdoc />
    public Task<FlaxRaycastHit> RaycastAsync(
        FlaxVector3 origin, FlaxVector3 direction, double? maxDistance, bool hitTriggers, CancellationToken cancellationToken = default)
    {
        var parameters = new { origin, direction, maxDistance, hitTriggers };
        return CallAsync<FlaxRaycastHit>(RequireHandshake(), "raycast", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxOverlap> OverlapAsync(FlaxVector3 center, double radius, bool hitTriggers, CancellationToken cancellationToken = default)
    {
        var parameters = new { center, radius, hitTriggers };
        return CallAsync<FlaxOverlap>(RequireHandshake(), "overlap", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxTerrains> GetTerrainInfoAsync(CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxTerrains>(RequireHandshake(), "terrain_info", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxTerrainHeight> GetTerrainHeightAsync(double x, double z, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxTerrainHeight>(RequireHandshake(), "terrain_height", new { x, z }, cancellationToken);
    }
}
