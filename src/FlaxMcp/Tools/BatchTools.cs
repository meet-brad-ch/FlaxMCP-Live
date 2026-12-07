using System.ComponentModel;
using System.Text.Json;
using FlaxMcp.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>One call of a batch: a tool name and its arguments.</summary>
/// <param name="Tool">The tool's name, as tools/list gives it.</param>
/// <param name="Arguments">The tool's arguments as a JSON object, or null for none.</param>
public sealed record BatchCall(string Tool, JsonElement? Arguments);

/// <summary>The result of one call of a batch.</summary>
/// <param name="Tool">The tool's name.</param>
/// <param name="IsError">The call failed.</param>
/// <param name="Result">The tool's structured result, or null.</param>
/// <param name="Text">The tool's text result, or the failure's reason.</param>
public sealed record BatchStep(string Tool, bool IsError, JsonElement? Result, string Text);

/// <summary>The result of a batch.</summary>
/// <param name="Completed">The calls that ran without a failure.</param>
/// <param name="Stopped">A call failed, and the calls after it did not run.</param>
/// <param name="Steps">The result of each call that ran, in order.</param>
public sealed record BatchResult(int Completed, bool Stopped, IReadOnlyList<BatchStep> Steps);

/// <summary>
/// Several tool calls in one request, in order, stopping at the first failure. A batch can call only the tools that this
/// server registered, so read-only mode, the code-execution gate and the toolset choice hold for it too.
/// </summary>
[McpServerToolType]
public sealed class BatchTools
{
    /// <summary>This tool's name: a batch does not call itself.</summary>
    internal const string ToolName = "batch_execute";

    /// <summary>The most calls of one batch.</summary>
    internal const int MaxCalls = 50;

    /// <summary>The services, for the registered tools.</summary>
    private readonly IServiceProvider _services;

    /// <summary>Creates the tool.</summary>
    /// <param name="services">The server's services, which hold the registered tools.</param>
    public BatchTools(IServiceProvider services)
    {
        _services = services;
    }

    /// <summary>Calls the tools in order and stops at the first failure.</summary>
    /// <param name="calls">The calls.</param>
    /// <param name="context">The request of this call, for the server and the request id of each tool call.</param>
    /// <param name="cancellationToken">Stops the batch.</param>
    /// <returns>The result of each call that ran.</returns>
    /// <exception cref="McpException">No call is given, there are more than 50, or a tool is unknown or is this tool.</exception>
    [McpServerTool(Name = "batch_execute", UseStructuredContent = true)]
    [Description(
        "Calls several tools in order in one request and returns each result. It stops at the first failure. " +
        "Each call is {tool, arguments}. A batch can call only the tools that this server lists, so read-only " +
        "mode and the code-execution gate stay in force. A batch cannot call batch_execute itself, and it holds " +
        "at most 50 calls. The tool checks every tool name before the first call runs."
    )]
    public async Task<BatchResult> ExecuteAsync(
        [Description("The calls: [{tool, arguments}], in order.")] IReadOnlyList<BatchCall> calls,
        RequestContext<CallToolRequestParams> context,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, McpServerTool> tools = RegisteredTools();
        CheckCalls(calls, tools);
        var steps = new List<BatchStep>();
        foreach (BatchCall call in calls)
        {
            McpServerTool tool = tools[call.Tool];
            BatchStep step = await CallToolAsync(tool, call, context, cancellationToken);
            steps.Add(step);
            if (step.IsError)
            {
                return new BatchResult(steps.Count - 1, true, steps);
            }
        }

        return new BatchResult(steps.Count, false, steps);
    }

    /// <summary>The tools that this server registered, by name.</summary>
    /// <returns>The tools.</returns>
    private Dictionary<string, McpServerTool> RegisteredTools()
    {
        IEnumerable<McpServerTool> registered = _services.GetServices<McpServerTool>();
        return registered.ToDictionary(tool => tool.ProtocolTool.Name, StringComparer.Ordinal);
    }

    /// <summary>Checks every call before the first one runs.</summary>
    /// <param name="calls">The calls.</param>
    /// <param name="tools">The registered tools.</param>
    /// <exception cref="McpException">No call is given, there are too many, or a tool is unknown or is this tool.</exception>
    private static void CheckCalls(IReadOnlyList<BatchCall> calls, Dictionary<string, McpServerTool> tools)
    {
        if (calls is null || calls.Count == 0)
        {
            throw new McpException("calls is empty: give the tool calls of the batch.");
        }

        if (calls.Count > MaxCalls)
        {
            throw new McpException($"The batch has {calls.Count} calls; at most {MaxCalls} are allowed.");
        }

        foreach (BatchCall call in calls)
        {
            if (call.Tool == ToolName)
            {
                throw new McpException($"A batch cannot call {ToolName} itself.");
            }

            if (!tools.ContainsKey(call.Tool))
            {
                throw new McpException($"The tool '{call.Tool}' is not registered on this server: see tools/list.");
            }

            bool isObject = call.Arguments is null || call.Arguments.Value.ValueKind == JsonValueKind.Object;
            if (!isObject)
            {
                throw new McpException($"The arguments of '{call.Tool}' must be a JSON object.");
            }
        }
    }

    /// <summary>Calls one tool; a failure becomes a failed step with its reason.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="call">The call.</param>
    /// <param name="context">The request of the batch.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The step's result.</returns>
    private static async Task<BatchStep> CallToolAsync(
        McpServerTool tool, BatchCall call, RequestContext<CallToolRequestParams> context, CancellationToken cancellationToken)
    {
        var parameters = new CallToolRequestParams { Name = call.Tool, Arguments = ReadArguments(call) };
        var request = new RequestContext<CallToolRequestParams>(context.Server, context.JsonRpcRequest, parameters);
        try
        {
            CallToolResult result = await tool.InvokeAsync(request, cancellationToken);
            bool isError = result.IsError ?? false;
            string text = ReadText(result);
            JsonElement? structured = ReadStructured(result);
            return new BatchStep(call.Tool, isError, structured, text);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The batch is the boundary of each call: the failure ends the batch and is its reported result.
            string reason = ToolErrors.Reason(exception);
            return new BatchStep(call.Tool, true, null, reason);
        }
    }

    /// <summary>The arguments of a call as the request's argument map.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The arguments by name. CheckCalls has checked that they are a JSON object or null.</returns>
    private static Dictionary<string, JsonElement> ReadArguments(BatchCall call)
    {
        var arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (call.Arguments is null)
        {
            return arguments;
        }

        JsonElement value = call.Arguments.Value;
        foreach (JsonProperty property in value.EnumerateObject())
        {
            arguments[property.Name] = property.Value.Clone();
        }

        return arguments;
    }

    /// <summary>The text blocks of a tool's result, joined by line breaks.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The text.</returns>
    private static string ReadText(CallToolResult result)
    {
        IEnumerable<string> texts = result.Content.OfType<TextContentBlock>().Select(block => block.Text);
        return string.Join("\n", texts);
    }

    /// <summary>The structured result of a tool, or null.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The structured result as JSON, or null when the tool gave none.</returns>
    private static JsonElement? ReadStructured(CallToolResult result)
    {
        if (result.StructuredContent is null)
        {
            return null;
        }

        JsonElement structured = JsonSerializer.SerializeToElement(result.StructuredContent);
        return structured;
    }
}
