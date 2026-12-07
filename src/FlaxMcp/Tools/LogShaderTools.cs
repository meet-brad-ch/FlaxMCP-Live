using System.ComponentModel;
using FlaxMcp.Configuration;
using FlaxMcp.Flax;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>The shader and material compile errors of the project's newest log.</summary>
[McpServerToolType]
public sealed class LogShaderTools
{
    /// <summary>The server options, for the project folder.</summary>
    private readonly IOptions<FlaxMcpOptions> _options;

    /// <summary>Creates the tool.</summary>
    /// <param name="options">The server options.</param>
    public LogShaderTools(IOptions<FlaxMcpOptions> options)
    {
        _options = options;
    }

    /// <summary>Reads the shader and material compile errors of the newest log.</summary>
    /// <returns>The newest 100 errors, each with its compiler lines, and their total count.</returns>
    /// <exception cref="InvalidOperationException">The project has no log file.</exception>
    [McpServerTool(Name = "logs_shader_errors", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the shader and material compile errors of the project's newest Logs/*.txt file, without running " +
        "the editor. It reports failed shader compiles with the compiler's lines (file, line, column, error " +
        "code, message). It also reports material and particle graph errors, and shader caches that did not " +
        "load. Returns the newest 100, oldest first, with the total count."
    )]
    public FlaxShaderErrors GetShaderErrors()
    {
        string projectFile = _options.Value.ResolveProjectFile();
        string projectFolder = Path.GetDirectoryName(projectFile)!;
        FileInfo? logFile = FlaxLogReader.FindLatestLogFile(projectFolder);
        if (logFile is null)
        {
            string logsFolder = Path.Combine(projectFolder, "Logs");
            throw new InvalidOperationException($"No log files found under '{logsFolder}'.");
        }

        string log = FlaxLogReader.ReadLog(logFile.FullName);
        string[] lines = log.Split(["\r\n", "\n"], StringSplitOptions.None);
        var reader = new FlaxShaderErrorReader(ResponseLimits.DefaultListTop);
        return reader.Read(logFile.Name, lines);
    }
}
