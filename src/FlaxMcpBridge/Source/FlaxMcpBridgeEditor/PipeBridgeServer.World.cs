using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FlaxEngine;
#if USE_LARGE_WORLDS
using Real = System.Double;
#else
using Real = System.Single;
#endif

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The world queries in the editor's physics scene, which answers in edit mode too (measured): a ray, a sphere overlap,
/// and the terrains with their surface height.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The length of a ray without a given length, in world units (10 km).</summary>
    private const double DefaultRayLength = 1_000_000;

    /// <summary>How far above the terrain's bounds the height ray starts, in world units.</summary>
    private const double TerrainRayStart = 100;

    /// <summary>All layers: the queries see every collider.</summary>
    private const uint AllLayers = uint.MaxValue;

    /// <summary>Casts a ray in the editor's physics scene.</summary>
    /// <param name="root">The request, with origin, direction, the optional maxDistance and hitTriggers.</param>
    /// <returns>Whether something was hit, and the hit's point, normal, distance and actor.</returns>
    /// <exception cref="ArgumentException">A value is not finite, the direction is zero, or the length is not above 0.</exception>
    private static Task<object> RaycastAsync(JsonElement root)
    {
        Vector3 origin = ReadFiniteVector(root, "origin");
        Vector3 direction = ReadFiniteVector(root, "direction");
        if (direction.Length <= 0)
        {
            throw new ArgumentException("The ray's direction must not be zero.");
        }

        double length = OptionalDoubleParam(root, "maxDistance") ?? DefaultRayLength;
        CheckPositive(length, "maxDistance");
        bool hitTriggers = OptionalBoolParam(root, "hitTriggers") ?? false;
        Vector3 unit = Vector3.Normalize(direction);
        return InvokeOnUpdateAsync(() => CastRay(origin, unit, length, hitTriggers));
    }

    /// <summary>Casts the ray. Main thread only.</summary>
    /// <param name="origin">The ray's start.</param>
    /// <param name="direction">The unit direction.</param>
    /// <param name="length">The ray's length.</param>
    /// <param name="hitTriggers">Hit trigger colliders too.</param>
    /// <returns>The answer.</returns>
    private static object CastRay(Vector3 origin, Vector3 direction, double length, bool hitTriggers)
    {
        float maxDistance = (float)length;
        bool hit = Physics.RayCast(origin, direction, out RayCastHit result, maxDistance, AllLayers, hitTriggers);
        if (!hit)
        {
            return new { hit = false };
        }

        object point = BuildVector3(result.Point.X, result.Point.Y, result.Point.Z);
        object normal = BuildVector3(result.Normal.X, result.Normal.Y, result.Normal.Z);
        double distance = result.Distance;
        string actorId = result.Collider.ID.ToString("D");
        string actorName = result.Collider.Name;
        return new { hit = true, point, normal, distance, actorId, actorName };
    }

    /// <summary>Finds the colliders and terrains that overlap a sphere.</summary>
    /// <param name="root">The request, with center, radius and the optional hitTriggers.</param>
    /// <returns>The actors: id, name and type.</returns>
    /// <exception cref="ArgumentException">A value is not finite, or the radius is not above 0.</exception>
    private static Task<object> OverlapAsync(JsonElement root)
    {
        Vector3 center = ReadFiniteVector(root, "center");
        double radius = RequireDoubleParam(root, "radius");
        CheckPositive(radius, "radius");
        bool hitTriggers = OptionalBoolParam(root, "hitTriggers") ?? false;
        return InvokeOnUpdateAsync(() => OverlapSphere(center, radius, hitTriggers));
    }

    /// <summary>Overlaps the sphere. Main thread only.</summary>
    /// <param name="center">The sphere's center.</param>
    /// <param name="radius">The sphere's radius.</param>
    /// <param name="hitTriggers">Find trigger colliders too.</param>
    /// <returns>The actors: id, name and type.</returns>
    private static object OverlapSphere(Vector3 center, double radius, bool hitTriggers)
    {
        float sphereRadius = (float)radius;
        // The PhysicsColliderActor overload: the Collider overload leaves out terrains (measured: 0 results on a terrain).
        Physics.OverlapSphere(center, sphereRadius, out PhysicsColliderActor[] found, AllLayers, hitTriggers);
        PhysicsColliderActor[] colliders = found ?? [];
        object[] actors = colliders.Select(BuildOverlapActor).ToArray();
        return new { actors };
    }

    /// <summary>The answer of one overlapping actor.</summary>
    /// <param name="actor">The actor.</param>
    /// <returns>Its id, name and type.</returns>
    private static object BuildOverlapActor(PhysicsColliderActor actor)
    {
        string id = actor.ID.ToString("D");
        string type = actor.GetType().Name;
        return new { id, name = actor.Name, type };
    }

    /// <summary>Lists the loaded terrains.</summary>
    /// <returns>Each terrain's id, name, patches, chunk size, LODs, heightmap size, patch size and bounds.</returns>
    private static Task<object> GetTerrainInfoAsync()
    {
        return InvokeOnUpdateAsync(() =>
        {
            object[] terrains = Level.GetActors<Terrain>().Select(BuildTerrainInfo).ToArray();
            return new { terrains };
        });
    }

    /// <summary>The answer of one terrain.</summary>
    /// <param name="terrain">The terrain.</param>
    /// <returns>Its id, name, patches, chunk size, LODs, heightmap size, patch size and bounds.</returns>
    private static object BuildTerrainInfo(Terrain terrain)
    {
        BoundingBox box = terrain.BoundingBox;
        string id = terrain.ID.ToString("D");
        object boundsMin = BuildVector3(box.Minimum.X, box.Minimum.Y, box.Minimum.Z);
        object boundsMax = BuildVector3(box.Maximum.X, box.Maximum.Y, box.Maximum.Z);
        return new
        {
            id,
            name = terrain.Name,
            patchCount = terrain.PatchesCount,
            chunkSize = terrain.ChunkSize,
            lodCount = terrain.LODCount,
            heightmapSize = terrain.HeightmapSize,
            patchSize = terrain.PatchSize,
            boundsMin,
            boundsMax,
        };
    }

    /// <summary>The surface height of the loaded terrains at a point, from the terrains' own collision.</summary>
    /// <param name="root">The request, with x and z.</param>
    /// <returns>The height and the terrain.</returns>
    /// <exception cref="ArgumentException">x or z is not finite.</exception>
    /// <exception cref="InvalidOperationException">No terrain surface lies at the point.</exception>
    private static Task<object> GetTerrainHeightAsync(JsonElement root)
    {
        double x = RequireDoubleParam(root, "x");
        double z = RequireDoubleParam(root, "z");
        bool finite = double.IsFinite(x) && double.IsFinite(z);
        if (!finite)
        {
            throw new ArgumentException($"x {x} and z {z} must be finite.");
        }

        return InvokeOnUpdateAsync(() => FindTerrainHeight(x, z));
    }

    /// <summary>Casts a ray down at the point against each terrain, and takes the highest surface. Main thread only.</summary>
    /// <param name="x">The point's x.</param>
    /// <param name="z">The point's z.</param>
    /// <returns>The height, the terrain's id and name.</returns>
    /// <exception cref="InvalidOperationException">No terrain surface lies at the point.</exception>
    private static object FindTerrainHeight(double x, double z)
    {
        Vector3 down = new Vector3(0, -1, 0);
        double bestHeight = double.NegativeInfinity;
        Terrain? bestTerrain = null;
        foreach (Terrain terrain in Level.GetActors<Terrain>())
        {
            BoundingBox box = terrain.BoundingBox;
            double top = box.Maximum.Y + TerrainRayStart;
            double span = top - box.Minimum.Y + TerrainRayStart;
            float length = (float)span;
            Real originX = (Real)x;
            Real originY = (Real)top;
            Real originZ = (Real)z;
            var origin = new Vector3(originX, originY, originZ);
            bool hit = terrain.RayCast(origin, down, out RayCastHit result, length);
            double height = result.Point.Y;
            if (hit && height > bestHeight)
            {
                bestHeight = height;
                bestTerrain = terrain;
            }
        }

        if (bestTerrain is null)
        {
            throw new InvalidOperationException($"No terrain surface lies at x {x}, z {z}: outside the terrains, or over a hole.");
        }

        string terrainId = bestTerrain.ID.ToString("D");
        return new { height = bestHeight, terrainId, terrainName = bestTerrain.Name };
    }

    /// <summary>Reads a vector parameter and checks that it is finite.</summary>
    /// <param name="root">The request.</param>
    /// <param name="name">The parameter's name.</param>
    /// <returns>The vector.</returns>
    /// <exception cref="ArgumentException">The parameter is missing or not finite.</exception>
    private static Vector3 ReadFiniteVector(JsonElement root, string name)
    {
        JsonElement value = RequireObjectParam(root, name);
        Vector3 vector = ReadVector3(value);
        if (!IsFinite(vector))
        {
            throw new ArgumentException($"{name} {vector} is not finite.");
        }

        return vector;
    }

    /// <summary>Checks that a length or radius is finite and above 0.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The value's name, for the message.</param>
    /// <exception cref="ArgumentException">The value is not finite or not above 0.</exception>
    private static void CheckPositive(double value, string name)
    {
        bool ok = double.IsFinite(value) && value > 0;
        if (!ok)
        {
            throw new ArgumentException($"{name} {value} must be a finite number above 0.");
        }
    }
}
