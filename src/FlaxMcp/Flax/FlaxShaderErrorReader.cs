using System.Text.RegularExpressions;

namespace FlaxMcp.Flax;

/// <summary>A shader or material compile error of the editor's log.</summary>
/// <param name="Time">The log's time stamp of the error, for example "00:02:38.347".</param>
/// <param name="Level">"Error" or "Warning".</param>
/// <param name="Text">The message and the compiler's lines after it, joined by line breaks.</param>
public sealed record FlaxShaderError(string Time, string Level, string Text);

/// <summary>The shader and material compile errors of a log file.</summary>
/// <param name="LogFile">The log file's name.</param>
/// <param name="Total">The number of errors in the log.</param>
/// <param name="Errors">The newest errors, oldest first.</param>
public sealed record FlaxShaderErrors(string LogFile, int Total, IReadOnlyList<FlaxShaderError> Errors);

/// <summary>
/// Finds the shader and material compile errors in the lines of a Flax log. The engine writes the compiler's output in
/// the same log message, so its lines follow the message's line without a time stamp of their own.
/// </summary>
public sealed partial class FlaxShaderErrorReader
{
    /// <summary>
    /// The texts of the engine's shader and material messages (ShadersCompilation.cpp, ShaderAssetBase.cpp,
    /// Material.cpp, ParticleEmitter.cpp).
    /// </summary>
    private static readonly string[] Markers =
    [
        "Failed to compile '",
        "Failed to compile shader '",
        "Shader compilation '",
        "Material error:",
        "Cannot generate material source code",
        "GPU Particles graph error:",
        "Cannot generate particle emitter GPU shader",
        "Using dummy material shader",
    ];

    /// <summary>The start of the message that names the generated source of a failed compile.</summary>
    private const string SourceMarker = "Source: ";

    /// <summary>The end of the message about a shader cache that did not load.</summary>
    private const string CacheMarker = "shader cache.";

    /// <summary>The number of newest errors that a read keeps.</summary>
    private readonly int _maxErrors;

    /// <summary>Creates a reader.</summary>
    /// <param name="maxErrors">The number of newest errors that a read keeps; at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">maxErrors is less than 1.</exception>
    public FlaxShaderErrorReader(int maxErrors)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxErrors, 1);
        _maxErrors = maxErrors;
    }

    /// <summary>Reads the shader and material errors of a log.</summary>
    /// <param name="logFile">The log file's name, for the result.</param>
    /// <param name="lines">The log's lines.</param>
    /// <returns>The newest errors and their total count.</returns>
    public FlaxShaderErrors Read(string logFile, IReadOnlyList<string> lines)
    {
        List<FlaxShaderError> errors = [];
        LogEntry? current = null;
        bool previousWasShader = false;
        foreach (string line in lines)
        {
            Match header = EntryHeader().Match(line);
            if (!header.Success)
            {
                current?.Lines.Add(line);
                continue;
            }

            AddEntry(errors, current);
            current = null;
            bool isShader = IsShaderMessage(header, previousWasShader);
            if (isShader)
            {
                current = new LogEntry(header.Groups["time"].Value, header.Groups["level"].Value, header.Groups["text"].Value);
            }

            previousWasShader = isShader;
        }

        AddEntry(errors, current);
        int total = errors.Count;
        int skip = Math.Max(0, total - _maxErrors);
        List<FlaxShaderError> newest = errors.GetRange(skip, total - skip);
        return new FlaxShaderErrors(logFile, total, newest);
    }

    /// <summary>Tells whether a log message is a shader or material compile message.</summary>
    /// <param name="header">The match of the message's first line.</param>
    /// <param name="previousWasShader">The message before it was a shader message.</param>
    /// <returns>True for an error or warning with a shader or material text.</returns>
    private static bool IsShaderMessage(Match header, bool previousWasShader)
    {
        string level = header.Groups["level"].Value;
        if (level != "Error" && level != "Warning")
        {
            return false;
        }

        string text = header.Groups["text"].Value;
        bool hasMarker = Markers.Any(marker => text.Contains(marker, StringComparison.Ordinal));
        bool isCache = text.StartsWith("Cannot load '", StringComparison.Ordinal) && text.EndsWith(CacheMarker, StringComparison.Ordinal);
        bool isSource = previousWasShader && text.StartsWith(SourceMarker, StringComparison.Ordinal);
        return hasMarker || isCache || isSource;
    }

    /// <summary>Adds a finished entry to the errors, without the blank lines at its end.</summary>
    /// <param name="errors">The errors.</param>
    /// <param name="entry">The entry, or null when there is none.</param>
    private static void AddEntry(List<FlaxShaderError> errors, LogEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        while (entry.Lines.Count > 0 && string.IsNullOrWhiteSpace(entry.Lines[^1]))
        {
            entry.Lines.RemoveAt(entry.Lines.Count - 1);
        }

        string text = string.Join("\n", entry.Lines);
        errors.Add(new FlaxShaderError(entry.Time, entry.Level, text));
    }

    /// <summary>The first line of a log message: "[ 00:02:38.347 ]: [Error] text".</summary>
    /// <returns>The expression, with the groups time, level and text.</returns>
    [GeneratedRegex(@"^\[ (?<time>\d{2}:\d{2}:\d{2}\.\d+) \]: \[(?<level>\w+)\] (?<text>.*)$")]
    private static partial Regex EntryHeader();

    /// <summary>A log message while its lines are read.</summary>
    private sealed class LogEntry
    {
        /// <summary>Starts an entry with the message's first line.</summary>
        /// <param name="time">The time stamp.</param>
        /// <param name="level">The level.</param>
        /// <param name="firstLine">The text of the first line.</param>
        public LogEntry(string time, string level, string firstLine)
        {
            Time = time;
            Level = level;
            Lines = [firstLine];
        }

        /// <summary>The time stamp.</summary>
        public string Time { get; }

        /// <summary>The level.</summary>
        public string Level { get; }

        /// <summary>The message's lines.</summary>
        public List<string> Lines { get; }
    }
}
