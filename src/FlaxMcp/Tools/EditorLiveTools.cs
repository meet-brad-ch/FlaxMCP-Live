using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>Editor tools of the live fork: checked compile, scene open and the bridge host's state.</summary>
[McpServerToolType]
public sealed class EditorLiveTools
{
    /// <summary>The editor's bridge.</summary>
    private readonly IFlaxBridgeClient _bridgeClient;

    /// <summary>Runs the compile as an exclusive job.</summary>
    private readonly FlaxJobManager _jobs;

    /// <summary>Compiles the scripts outside the editor before the editor's compile.</summary>
    private readonly IFlaxScriptChecker _checker;

    /// <summary>Creates the tools.</summary>
    /// <param name="bridgeClient">The editor's bridge.</param>
    /// <param name="jobs">The server's job manager.</param>
    /// <param name="checker">Compiles the scripts outside the editor.</param>
    public EditorLiveTools(IFlaxBridgeClient bridgeClient, FlaxJobManager jobs, IFlaxScriptChecker checker)
    {
        _bridgeClient = bridgeClient;
        _jobs = jobs;
        _checker = checker;
    }

    /// <summary>Checks the scripts outside the editor, then compiles them in the editor and waits for the reload.</summary>
    /// <param name="progress">Receives the compile's progress messages; may be null.</param>
    /// <param name="cancellationToken">Stops the wait, not the compile.</param>
    /// <returns>The compile's outcome.</returns>
    /// <exception cref="McpException">The compile is still running after its deadline, or failed.</exception>
    [McpServerTool(Name = "editor_compile", UseStructuredContent = true)]
    [Description(
        "Compiles the project's scripts and returns after the editor reloads and settles. First, the tool compiles " +
        "the scripts outside the editor with the compiler arguments that Flax.Build last used (build_check_scripts). " +
        "Errors come back at once, structured (file, line, column, code), and the editor does not change. After a " +
        "clean check, the tool stops play mode and the editor compiles. The outcome is reloaded, unchanged or failed " +
        "(build tool lines in BuildErrors). Check tells how the check went: passed, failed, or unavailable with the " +
        "reason. Use this tool when the editor is open. With no editor, use build_compile_scripts. To find errors " +
        "without a change in the editor, use build_check_scripts."
    )]
    public Task<FlaxEditorCompileResult> CompileAsync(
        IProgress<ProgressNotificationValue>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return EditorJobRunner.RunAsync(
            _jobs,
            "compile",
            jobProgress => FlaxCheckedCompile.RunAsync(_checker, _bridgeClient, jobProgress, CancellationToken.None),
            EditorJobRunner.CompileDeadline,
            progress,
            cancellationToken);
    }

    /// <summary>Opens a scene in the editor and waits until it has loaded.</summary>
    /// <param name="path">The scene asset path, absolute or relative to Content/.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The opened scene.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is null, empty or white space.</exception>
    [McpServerTool(Name = "editor_open_scene", UseStructuredContent = true)]
    [Description(
        "Opens a scene in the live Flax Editor and returns after the scene loads. The path is absolute or " +
        "relative to the project's Content folder (for example Scenes/Main.scene). It replaces the open scenes. " +
        "Refused during play mode, and while an open scene has unsaved changes (save them, or use " +
        "editor_load_scene_additive)."
    )]
    public Task<FlaxEditorOpenSceneResult> OpenSceneAsync(
        [Description("Scene asset path, absolute or relative to Content/, ending in .scene.")] string path,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return _bridgeClient.OpenSceneAsync(path, cancellationToken);
    }

    /// <summary>Reads the state of the bridge host.</summary>
    /// <param name="collect">Run a full garbage collection before counting the old plugin load contexts.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The host's state.</returns>
    [McpServerTool(Name = "editor_host_status", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the state of the bridge host, the pipe server that outlives script reloads. The state holds its " +
        "version and start time, the attached plugin generation, and the attach and detach counts. It also holds " +
        "the editor's memory and garbage collections, and the count of old plugin load contexts that are still " +
        "alive. Each of these contexts is a reload that leaks. collect=true runs a full garbage collection " +
        "first, so that the count is a measurement. On a large heap, the collection takes long."
    )]
    public Task<FlaxBridgeHostStatus> GetHostStatusAsync(
        [Description("Run a full garbage collection before counting the old plugin load contexts.")] bool collect = false,
        CancellationToken cancellationToken = default)
    {
        return _bridgeClient.GetHostStatusAsync(collect, cancellationToken);
    }
}
