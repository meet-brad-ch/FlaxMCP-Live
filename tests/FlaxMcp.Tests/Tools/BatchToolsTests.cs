using System.Text.Json;
using FlaxMcp.Tools;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The batch tool calls the registered tools in order and stops at the first failure.</summary>
public sealed class BatchToolsTests
{
    /// <summary>The calls run in their order, and each result comes back.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ExecuteAsync_CallsTheToolsInOrder()
    {
        var log = new List<string>();
        BatchTools tool = CreateBatch(log);

        BatchResult result = await tool.ExecuteAsync(
            [Call("first"), Call("second")], CreateContext(), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], log);
        Assert.Equal(2, result.Completed);
        Assert.False(result.Stopped);
        Assert.Equal("done first", result.Steps[0].Text);
    }

    /// <summary>A failing call ends the batch: the calls after it do not run.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ExecuteAsync_StopsAtTheFirstFailure()
    {
        var log = new List<string>();
        BatchTools tool = CreateBatch(log);

        BatchResult result = await tool.ExecuteAsync(
            [Call("first"), Call("fails"), Call("second")], CreateContext(), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "fails"], log);
        Assert.True(result.Stopped);
        Assert.Equal(1, result.Completed);
        Assert.True(result.Steps[1].IsError);
        Assert.Contains("broken on purpose", result.Steps[1].Text, StringComparison.Ordinal);
    }

    /// <summary>A tool that the server did not register is refused before any call runs.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ExecuteAsync_WithAnUnknownTool_Throws()
    {
        var log = new List<string>();
        BatchTools tool = CreateBatch(log);

        McpException error = await Assert.ThrowsAsync<McpException>(() => tool.ExecuteAsync(
            [Call("first"), Call("editor_execute_csharp")], CreateContext(), TestContext.Current.CancellationToken));

        Assert.Contains("not registered", error.Message, StringComparison.Ordinal);
        Assert.Empty(log);
    }

    /// <summary>A batch cannot call itself.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ExecuteAsync_WithItself_Throws()
    {
        var log = new List<string>();
        BatchTools tool = CreateBatch(log);

        await Assert.ThrowsAsync<McpException>(() => tool.ExecuteAsync(
            [Call(BatchTools.ToolName)], CreateContext(), TestContext.Current.CancellationToken));

        Assert.Empty(log);
    }

    /// <summary>A batch with three registered tools: two that log their name, and one that fails after it logs.</summary>
    /// <param name="log">Receives the names of the tools that ran.</param>
    /// <returns>The batch tool.</returns>
    private static BatchTools CreateBatch(List<string> log)
    {
        var services = new ServiceCollection();
        services.AddSingleton(McpServerTool.Create(() => Run(log, "first"), new McpServerToolCreateOptions { Name = "first" }));
        services.AddSingleton(McpServerTool.Create(() => Run(log, "second"), new McpServerToolCreateOptions { Name = "second" }));
        services.AddSingleton(McpServerTool.Create(() => Fail(log), new McpServerToolCreateOptions { Name = "fails" }));
        ServiceProvider provider = services.BuildServiceProvider();
        return new BatchTools(provider);
    }

    /// <summary>A tool body that logs its name and returns a text.</summary>
    /// <param name="log">The log.</param>
    /// <param name="name">The tool's name.</param>
    /// <returns>The text.</returns>
    private static string Run(List<string> log, string name)
    {
        log.Add(name);
        return "done " + name;
    }

    /// <summary>A tool body that logs its name and fails.</summary>
    /// <param name="log">The log.</param>
    /// <returns>Nothing: it throws.</returns>
    /// <exception cref="McpException">Always.</exception>
    private static string Fail(List<string> log)
    {
        log.Add("fails");
        throw new McpException("broken on purpose");
    }

    /// <summary>A call without arguments.</summary>
    /// <param name="tool">The tool's name.</param>
    /// <returns>The call.</returns>
    private static BatchCall Call(string tool)
    {
        return new BatchCall(tool, null);
    }

    /// <summary>The request of the batch call itself, on a server that is never started.</summary>
    /// <returns>A request context.</returns>
    private static RequestContext<CallToolRequestParams> CreateContext()
    {
        var transport = new StreamServerTransport(new MemoryStream(), new MemoryStream(), "batch-test", null);
        McpServer server = McpServer.Create(transport, new McpServerOptions(), null, null);
        var request = new JsonRpcRequest { Method = "tools/call", Id = new RequestId(1) };
        var parameters = new CallToolRequestParams { Name = BatchTools.ToolName };
        return new RequestContext<CallToolRequestParams>(server, request, parameters);
    }
}
