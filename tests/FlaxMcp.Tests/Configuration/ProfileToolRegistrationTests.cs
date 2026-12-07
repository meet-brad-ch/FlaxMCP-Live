using FlaxMcp.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Xunit;

namespace FlaxMcp.Tests.Configuration;

/// <summary>The profile and shader-log tools are registered in their toolsets and stay in read-only mode.</summary>
public sealed class ProfileToolRegistrationTests
{
    /// <summary>The names of the tools that the options register.</summary>
    /// <param name="options">The server options.</param>
    /// <returns>The tool names.</returns>
    private static List<string> RegisteredNames(FlaxMcpOptions options)
    {
        var services = new ServiceCollection();
        ToolRegistration.AddTools(services, options);
        using ServiceProvider provider = services.BuildServiceProvider();
        return [.. provider.GetServices<McpServerTool>().Select(tool => tool.ProtocolTool.Name)];
    }

    /// <summary>In read-only mode the three tools stay: they only read.</summary>
    [Fact]
    public void AddTools_WithReadOnly_KeepsTheProfileTools()
    {
        List<string> names = RegisteredNames(new FlaxMcpOptions { ReadOnly = true });

        Assert.Contains("editor_frame_stats", names);
        Assert.Contains("editor_gpu_profile", names);
        Assert.Contains("logs_shader_errors", names);
    }

    /// <summary>The editor toolset holds the profile tools; the logs toolset holds the shader-log tool.</summary>
    [Fact]
    public void AddTools_WithToolsets_PutsTheToolsInTheirToolsets()
    {
        List<string> editor = RegisteredNames(new FlaxMcpOptions { Toolsets = "editor" });
        List<string> logs = RegisteredNames(new FlaxMcpOptions { Toolsets = "logs" });

        Assert.Contains("editor_frame_stats", editor);
        Assert.Contains("editor_gpu_profile", editor);
        Assert.DoesNotContain("logs_shader_errors", editor);
        Assert.Contains("logs_shader_errors", logs);
        Assert.DoesNotContain("editor_frame_stats", logs);
    }
}
