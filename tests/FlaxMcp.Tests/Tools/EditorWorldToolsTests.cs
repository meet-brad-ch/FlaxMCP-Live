using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The world query tools check their values and forward them to the bridge.</summary>
public sealed class EditorWorldToolsTests
{
    /// <summary>A ray's start, direction, length and trigger choice reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task RaycastAsync_ForwardsTheRay()
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        await tool.RaycastAsync(new FlaxVector3(0, 1000, 0), new FlaxVector3(0, -1, 0), 5000, true,
            TestContext.Current.CancellationToken);

        Assert.Equal(new FlaxVector3(0, -1, 0), client.Direction);
        Assert.Equal(5000, client.MaxDistance);
        Assert.True(client.HitTriggers);
    }

    /// <summary>A zero direction, a value that is not finite, or a length not above 0 is refused.</summary>
    /// <param name="y">The direction's y.</param>
    /// <param name="length">The ray's length.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(0.0, 100.0)]
    [InlineData(double.NaN, 100.0)]
    [InlineData(-1.0, 0.0)]
    public async Task RaycastAsync_WithAWrongValue_Throws(double y, double length)
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        await Assert.ThrowsAsync<McpException>(() => tool.RaycastAsync(
            new FlaxVector3(0, 0, 0), new FlaxVector3(0, y, 0), length, false, TestContext.Current.CancellationToken));

        Assert.Null(client.Direction);
    }

    /// <summary>A sphere's center and radius reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task OverlapAsync_ForwardsTheSphere()
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        await tool.OverlapAsync(new FlaxVector3(10, 20, 30), 50, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new FlaxVector3(10, 20, 30), client.Center);
        Assert.Equal(50, client.Radius);
    }

    /// <summary>A radius not above 0 is refused before the bridge is called.</summary>
    /// <param name="radius">The radius.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.PositiveInfinity)]
    public async Task OverlapAsync_WithAWrongRadius_Throws(double radius)
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        await Assert.ThrowsAsync<McpException>(() => tool.OverlapAsync(
            new FlaxVector3(0, 0, 0), radius, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Null(client.Center);
    }

    /// <summary>The terrain list comes from the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetTerrainInfoAsync_ReturnsTheBridgeResult()
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        FlaxTerrains terrains = await tool.GetTerrainInfoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Ground", terrains.Terrains[0].Name);
    }

    /// <summary>A point's x and z reach the bridge; a value that is not finite is refused.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetTerrainHeightAsync_ForwardsThePoint()
    {
        var client = new StubWorldClient();
        var tool = new EditorWorldTools(client);

        await tool.GetTerrainHeightAsync(5_000_000.25, -300, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<McpException>(
            () => tool.GetTerrainHeightAsync(double.NaN, 0, TestContext.Current.CancellationToken));

        Assert.Equal(5_000_000.25, client.X);
        Assert.Equal(-300, client.Z);
    }

    /// <summary>A world client that records its requests.</summary>
    private sealed class StubWorldClient : IFlaxWorldClient
    {
        /// <summary>The direction of the last ray.</summary>
        public FlaxVector3? Direction { get; private set; }

        /// <summary>The length of the last ray.</summary>
        public double? MaxDistance { get; private set; }

        /// <summary>The trigger choice of the last ray.</summary>
        public bool HitTriggers { get; private set; }

        /// <summary>The center of the last overlap.</summary>
        public FlaxVector3? Center { get; private set; }

        /// <summary>The radius of the last overlap.</summary>
        public double Radius { get; private set; }

        /// <summary>The x of the last height request.</summary>
        public double X { get; private set; }

        /// <summary>The z of the last height request.</summary>
        public double Z { get; private set; }

        /// <inheritdoc />
        public Task<FlaxRaycastHit> RaycastAsync(
            FlaxVector3 origin, FlaxVector3 direction, double? maxDistance, bool hitTriggers, CancellationToken cancellationToken = default)
        {
            Direction = direction;
            MaxDistance = maxDistance;
            HitTriggers = hitTriggers;
            return Task.FromResult(new FlaxRaycastHit(false, null, null, null, null, null));
        }

        /// <inheritdoc />
        public Task<FlaxOverlap> OverlapAsync(FlaxVector3 center, double radius, bool hitTriggers, CancellationToken cancellationToken = default)
        {
            Center = center;
            Radius = radius;
            return Task.FromResult(new FlaxOverlap([]));
        }

        /// <inheritdoc />
        public Task<FlaxTerrains> GetTerrainInfoAsync(CancellationToken cancellationToken = default)
        {
            var corner = new FlaxVector3(0, 0, 0);
            FlaxTerrainInfo ground = new("id", "Ground", 1, 15, 1, 61, 6000, corner, corner);
            return Task.FromResult(new FlaxTerrains([ground]));
        }

        /// <inheritdoc />
        public Task<FlaxTerrainHeight> GetTerrainHeightAsync(double x, double z, CancellationToken cancellationToken = default)
        {
            X = x;
            Z = z;
            return Task.FromResult(new FlaxTerrainHeight(250, "id", "Ground"));
        }
    }
}
