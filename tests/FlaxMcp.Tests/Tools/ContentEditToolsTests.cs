using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The content tools check their paths and forward them to the bridge.</summary>
public sealed class ContentEditToolsTests
{
    /// <summary>A folder path reaches the bridge; an empty path is refused.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task CreateFolderAsync_ForwardsThePath()
    {
        var client = new StubContentClient();
        var tool = new ContentEditTools(client);

        await tool.CreateFolderAsync("Textures/Rocks", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<McpException>(() => tool.CreateFolderAsync(" ", TestContext.Current.CancellationToken));

        Assert.Equal("Textures/Rocks", client.Path);
    }

    /// <summary>A move sends the old and the new path.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task MoveAsync_ForwardsBothPaths()
    {
        var client = new StubContentClient();
        var tool = new ContentEditTools(client);

        await tool.MoveContentAsync("Materials/Rock.flax", "Materials/Old/Rock.flax", TestContext.Current.CancellationToken);

        Assert.Equal("Materials/Rock.flax", client.Path);
        Assert.Equal("Materials/Old/Rock.flax", client.NewPath);
    }

    /// <summary>A delete sends the recursive flag as given.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task DeleteAsync_ForwardsRecursive()
    {
        var client = new StubContentClient();
        var tool = new ContentEditTools(client);

        await tool.DeleteContentAsync("Materials/Old", true, TestContext.Current.CancellationToken);

        Assert.Equal("Materials/Old", client.Path);
        Assert.True(client.Recursive);
    }

    /// <summary>A reimport sends the asset path.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ReimportAsync_ForwardsThePath()
    {
        var client = new StubContentClient();
        var tool = new ContentEditTools(client);

        await tool.ReimportAsync("Textures/Rock.flax", TestContext.Current.CancellationToken);

        Assert.Equal("Textures/Rock.flax", client.Path);
    }
}
