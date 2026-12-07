using System.Globalization;
using System.Text;
using FlaxMcp.Configuration;
using FlaxMcp.Flax;
using FlaxMcp.Tools;
using Microsoft.Extensions.Options;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The shader errors of the newest log, read from lines that the engine wrote for a broken shader.</summary>
public sealed class LogShaderToolsTests : IDisposable
{
    /// <summary>
    /// The engine's lines for a shader with an undeclared identifier (Flax 1.13, an imported .shader file): the compile
    /// message carries the compiler's lines without time stamps, then a line with one space.
    /// </summary>
    private const string BrokenShaderLog =
        "[ 00:02:38.207 ]: [Info] Register asset bbd04e75:FlaxEngine.Shader 'C:/Game/Content/BrokenProbe.flax'\r\n" +
        "[ 00:02:38.345 ]: [Info] Compiling shader 'C:/Game/Content/BrokenProbe.flax':bbd04e75...\r\n" +
        "[ 00:02:38.347 ]: [Error] Failed to compile 'BrokenProbe'. C:\\Game\\BrokenProbe(6,12-26): error X3004: undeclared identifier 'undefined_value'\r\n" +
        "C:\\Game\\BrokenProbe(6,5-27): error X3080: 'PS_Broken': function must return a value\r\n" +
        " \r\n" +
        "[ 00:02:38.347 ]: [Error] Failed to compile 'PS_Broken'\r\n" +
        "[ 00:02:38.348 ]: [Error] Shader compilation 'BrokenProbe' failed (profile: DirectX SM5)\r\n" +
        "[ 00:02:38.348 ]: [Error] Source: C:/Game/Cache/Shaders/Source/BrokenProbe.hlsl\r\n" +
        "[ 00:02:38.348 ]: [Error] Failed to compile shader 'FlaxEngine.Shader, bbd04e75, C:/Game/Content/BrokenProbe.flax'\r\n" +
        "[ 00:02:38.348 ]: [Error] Cannot load 'FlaxEngine.Shader, bbd04e75, C:/Game/Content/BrokenProbe.flax' shader cache.\r\n" +
        "[ 00:02:38.348 ]: [Error] Loading asset 'FlaxEngine.Shader, bbd04e75, C:/Game/Content/BrokenProbe.flax' result: Failed.\r\n" +
        "[ 00:02:38.348 ]: [Warning] 'Content Load Task (4)' failed with result: AssetLoadError\r\n";

    /// <summary>The project folder of the test.</summary>
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "FlaxMcpTests_" + Guid.NewGuid().ToString("N"));

    /// <summary>The project's Logs folder.</summary>
    private readonly string _logsDir;

    /// <summary>The tool under test.</summary>
    private readonly LogShaderTools _tool;

    /// <summary>Creates a project with an empty Logs folder.</summary>
    public LogShaderToolsTests()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "Game.flaxproj"), """{ "Name": "Game" }""");
        _logsDir = Path.Combine(_tempDir, "Logs");
        Directory.CreateDirectory(_logsDir);
        var options = Options.Create(new FlaxMcpOptions { ProjectPath = _tempDir });
        _tool = new LogShaderTools(options);
    }

    /// <summary>Deletes the project folder.</summary>
    public void Dispose()
    {
        Directory.Delete(_tempDir, recursive: true);
    }

    /// <summary>Each shader message is one error; the compile error keeps the compiler's second line.</summary>
    [Fact]
    public void GetShaderErrors_ReturnsEachErrorWithItsCompilerLines()
    {
        WriteLogFile("Log_1.txt", BrokenShaderLog);

        FlaxShaderErrors result = _tool.GetShaderErrors();

        Assert.Equal("Log_1.txt", result.LogFile);
        Assert.Equal(6, result.Total);
        FlaxShaderError compile = result.Errors[0];
        Assert.Equal("00:02:38.347", compile.Time);
        Assert.Equal("Error", compile.Level);
        Assert.Contains("error X3004: undeclared identifier 'undefined_value'", compile.Text, StringComparison.Ordinal);
        Assert.EndsWith("error X3080: 'PS_Broken': function must return a value", compile.Text, StringComparison.Ordinal);
        Assert.Equal("Source: C:/Game/Cache/Shaders/Source/BrokenProbe.hlsl", result.Errors[3].Text);
        Assert.EndsWith("shader cache.", result.Errors[5].Text, StringComparison.Ordinal);
    }

    /// <summary>Other errors and warnings, a script build failure among them, are not shader errors.</summary>
    [Fact]
    public void GetShaderErrors_IgnoresOtherErrors()
    {
        WriteLogFile(
            "Log_1.txt",
            "[ 00:00:01.000 ]: [Error] Failed to compile game scripts.\r\n" +
            "[ 00:00:02.000 ]: [Error] Source: C:/Game/Source/Game.cs\r\n" +
            "[ 00:00:03.000 ]: [Warning] Missing script\r\n" +
            "[ 00:00:04.000 ]: [Info] Failed to compile 'X'. info lines are not errors\r\n");

        FlaxShaderErrors result = _tool.GetShaderErrors();

        Assert.Equal(0, result.Total);
        Assert.Empty(result.Errors);
    }

    /// <summary>A log with more than 100 shader errors gives the newest 100 and the total.</summary>
    [Fact]
    public void GetShaderErrors_KeepsTheNewest100()
    {
        var log = new StringBuilder();
        for (int index = 0; index < 120; index++)
        {
            log.Append(CultureInfo.InvariantCulture, $"[ 00:00:{index / 10:00}.{index:000} ]: [Error] Material error: node {index}\r\n");
        }

        WriteLogFile("Log_1.txt", log.ToString());

        FlaxShaderErrors result = _tool.GetShaderErrors();

        Assert.Equal(120, result.Total);
        Assert.Equal(ResponseLimits.DefaultListTop, result.Errors.Count);
        Assert.Equal("Material error: node 20", result.Errors[0].Text);
        Assert.Equal("Material error: node 119", result.Errors[^1].Text);
    }

    /// <summary>A project without a log file fails with the reason.</summary>
    [Fact]
    public void GetShaderErrors_WithNoLogFiles_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => _tool.GetShaderErrors());
    }

    /// <summary>Writes a log file as the engine does: UTF-16 without a byte order mark.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="content">The text.</param>
    private void WriteLogFile(string name, string content)
    {
        string path = Path.Combine(_logsDir, name);
        File.WriteAllBytes(path, Encoding.Unicode.GetBytes(content));
    }
}
