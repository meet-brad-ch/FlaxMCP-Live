using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The import tools check their files and job ids and forward them to the bridge.</summary>
public sealed class EditorImportToolsTests
{
    /// <summary>The files and the folder reach the bridge.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportAssetsAsync_ForwardsTheFiles()
    {
        var client = new StubContentClient();
        var tool = new EditorImportTools(client);

        await tool.ImportAssetsAsync(["C:/In/a.png", "C:/In/b.png"], "Textures", "ColorRGBA", TestContext.Current.CancellationToken);

        Assert.Equal(["C:/In/a.png", "C:/In/b.png"], client.Files);
        Assert.Equal("Textures", client.Path);
        Assert.Equal("ColorRGBA", client.TextureType);
    }

    /// <summary>An unknown texture type is refused before the bridge is called.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportAssetsAsync_WithAWrongTextureType_Throws()
    {
        var client = new StubContentClient();
        var tool = new EditorImportTools(client);

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => tool.ImportAssetsAsync(["C:/In/a.png"], "Textures", "RGBA8", TestContext.Current.CancellationToken));

        Assert.Contains("ColorRGBA", error.Message, StringComparison.Ordinal);
        Assert.Null(client.Files);
    }

    /// <summary>An empty file list is refused before the bridge is called.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportAssetsAsync_WithoutFiles_Throws()
    {
        var client = new StubContentClient();
        var tool = new EditorImportTools(client);

        await Assert.ThrowsAsync<McpException>(() => tool.ImportAssetsAsync([], "Textures", null, TestContext.Current.CancellationToken));

        Assert.Null(client.Files);
    }

    /// <summary>A status request sends the trimmed job id.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportStatusAsync_ForwardsTheJobId()
    {
        var client = new StubContentClient();
        var tool = new EditorImportTools(client);

        await tool.GetImportStatusAsync(" job1 ", TestContext.Current.CancellationToken);

        Assert.Equal("job1", client.JobId);
    }
}
