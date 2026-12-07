using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// The world queries of the live editor in its physics scene, which answers in edit mode too: a ray, a sphere overlap,
/// the terrains and their surface height.
/// </summary>
[McpServerToolType]
public sealed class EditorWorldTools
{
    /// <summary>The bridge client that runs the queries.</summary>
    private readonly IFlaxWorldClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Runs the queries through the bridge.</param>
    public EditorWorldTools(IFlaxWorldClient client)
    {
        _client = client;
    }

    /// <summary>Casts a ray in the editor's physics scene.</summary>
    /// <param name="origin">The ray's start.</param>
    /// <param name="direction">The ray's direction.</param>
    /// <param name="maxDistance">The ray's length, or null for 10 km.</param>
    /// <param name="hitTriggers">Hit trigger colliders too.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The first hit, or that nothing was hit.</returns>
    /// <exception cref="McpException">A value is not finite, the direction is zero, or the length is not above 0.</exception>
    [McpServerTool(Name = "editor_raycast", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Casts a ray in the live editor's physics scene, in edit mode or play mode. Returns the first hit: " +
        "point, normal, distance, and the hit collider or terrain. Without a hit, returns hit=false. World units " +
        "are centimetres. The direction does not have to be unit length. Use it to put an object on the ground " +
        "or to check a line of sight."
    )]
    public Task<FlaxRaycastHit> RaycastAsync(
        [Description("Ray start {x, y, z}.")] FlaxVector3 origin,
        [Description("Ray direction {x, y, z}, not zero. For example, {0, -1, 0} points down.")] FlaxVector3 direction,
        [Description("Ray length in centimetres, above 0. Omit it for 10 km.")] double? maxDistance = null,
        [Description("Hit trigger colliders too.")] bool hitTriggers = false,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.CheckVector(origin, nameof(origin));
        ToolArgumentChecks.CheckVector(direction, nameof(direction));
        bool isZero = direction.X == 0 && direction.Y == 0 && direction.Z == 0;
        if (isZero)
        {
            throw new McpException("direction is zero: give the direction of the ray.");
        }

        if (maxDistance is not null)
        {
            ToolArgumentChecks.CheckPositive(maxDistance.Value, nameof(maxDistance));
        }

        return _client.RaycastAsync(origin, direction, maxDistance, hitTriggers, cancellationToken);
    }

    /// <summary>Finds the colliders and terrains that overlap a sphere.</summary>
    /// <param name="center">The sphere's center.</param>
    /// <param name="radius">The sphere's radius.</param>
    /// <param name="hitTriggers">Find trigger colliders too.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The actors.</returns>
    /// <exception cref="McpException">A value is not finite, or the radius is not above 0.</exception>
    [McpServerTool(Name = "editor_overlap", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the colliders and terrains that overlap a sphere in the live editor's physics scene: id, name and " +
        "class. Use it to check that a place is free before an object goes there."
    )]
    public Task<FlaxOverlap> OverlapAsync(
        [Description("Sphere center {x, y, z}.")] FlaxVector3 center,
        [Description("Sphere radius in centimetres, above 0.")] double radius,
        [Description("Find trigger colliders too.")] bool hitTriggers = false,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.CheckVector(center, nameof(center));
        ToolArgumentChecks.CheckPositive(radius, nameof(radius));
        return _client.OverlapAsync(center, radius, hitTriggers, cancellationToken);
    }

    /// <summary>Lists the loaded terrains.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The terrains.</returns>
    [McpServerTool(Name = "editor_terrain_info", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Lists the terrains of the open scenes. For each terrain: id, name, patch count, chunk size, LOD count, " +
        "the heightmap size and size of a patch, and the bounds in world units."
    )]
    public Task<FlaxTerrains> GetTerrainInfoAsync(CancellationToken cancellationToken = default)
    {
        return _client.GetTerrainInfoAsync(cancellationToken);
    }

    /// <summary>Reads the terrain's surface height at a point.</summary>
    /// <param name="x">The point's x.</param>
    /// <param name="z">The point's z.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The height and the terrain.</returns>
    /// <exception cref="McpException">x or z is not finite.</exception>
    [McpServerTool(Name = "editor_terrain_height", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the surface height of the open scenes' terrains at world x, z (centimetres, large-world " +
        "doubles). The height comes from the terrains' own collision, so other colliders above the ground do not " +
        "change it. Fails outside the terrains and over a hole."
    )]
    public Task<FlaxTerrainHeight> GetTerrainHeightAsync(
        [Description("World x in centimetres.")] double x,
        [Description("World z in centimetres.")] double z,
        CancellationToken cancellationToken = default)
    {
        ToolArgumentChecks.CheckFinite(x, nameof(x));
        ToolArgumentChecks.CheckFinite(z, nameof(z));
        return _client.GetTerrainHeightAsync(x, z, cancellationToken);
    }
}
