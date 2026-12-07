using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The profile tools check their counts and forward them to the bridge.</summary>
public sealed class EditorProfileToolsTests
{
    /// <summary>A frame count in range reaches the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetFrameStatsAsync_ForwardsTheFrameCount()
    {
        var client = new StubProfileClient();
        var tool = new EditorProfileTools(client);

        await tool.GetFrameStatsAsync(120, TestContext.Current.CancellationToken);

        Assert.Equal(120, client.Frames);
    }

    /// <summary>A frame count below 1 or above 300 is refused before the bridge is called.</summary>
    /// <param name="frames">The count.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(301)]
    public async Task GetFrameStatsAsync_OutOfRange_Throws(int frames)
    {
        var client = new StubProfileClient();
        var tool = new EditorProfileTools(client);

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => tool.GetFrameStatsAsync(frames, TestContext.Current.CancellationToken));

        Assert.Contains("1..300", error.Message, StringComparison.Ordinal);
        Assert.Null(client.Frames);
    }

    /// <summary>The frame count and the pass count reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetGpuProfileAsync_ForwardsFramesAndTop()
    {
        var client = new StubProfileClient();
        var tool = new EditorProfileTools(client);

        await tool.GetGpuProfileAsync(10, 5, TestContext.Current.CancellationToken);

        Assert.Equal(10, client.Frames);
        Assert.Equal(5, client.Top);
    }

    /// <summary>A pass count below 1 or above 100, or a wrong frame count, is refused before the bridge is called.</summary>
    /// <param name="frames">The frame count.</param>
    /// <param name="top">The pass count.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(30, 0)]
    [InlineData(30, 101)]
    [InlineData(0, 20)]
    public async Task GetGpuProfileAsync_OutOfRange_Throws(int frames, int top)
    {
        var client = new StubProfileClient();
        var tool = new EditorProfileTools(client);

        await Assert.ThrowsAsync<McpException>(
            () => tool.GetGpuProfileAsync(frames, top, TestContext.Current.CancellationToken));

        Assert.Null(client.Frames);
    }

    /// <summary>A profile client that records its requests and returns empty profiles.</summary>
    private sealed class StubProfileClient : IFlaxProfileClient
    {
        /// <summary>The frame count of the last request, or null before one.</summary>
        public int? Frames { get; private set; }

        /// <summary>The pass count of the last GPU profile request, or null before one.</summary>
        public int? Top { get; private set; }

        /// <inheritdoc />
        public Task<FlaxFrameStats> GetFrameStatsAsync(int frames, CancellationToken cancellationToken = default)
        {
            Frames = frames;
            var zero = new FlaxTiming(0, 0);
            return Task.FromResult(new FlaxFrameStats(frames, 0, 0, zero, zero, 0, zero, zero, 0, 0, 0, 0, 0, 0, false));
        }

        /// <inheritdoc />
        public Task<FlaxGpuProfile> GetGpuProfileAsync(int frames, int top, CancellationToken cancellationToken = default)
        {
            Frames = frames;
            Top = top;
            var zero = new FlaxTiming(0, 0);
            return Task.FromResult(new FlaxGpuProfile(frames, 0, zero, [], 0, false));
        }
    }
}
