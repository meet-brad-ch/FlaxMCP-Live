using FlaxMcp.Flax;
using ModelContextProtocol;

namespace FlaxMcp.Tools;

/// <summary>
/// The argument checks of the fork's tool classes. A failed check throws McpException, whose message reaches the client.
/// </summary>
internal static class ToolArgumentChecks
{
    /// <summary>Checks that a value lies in a range.</summary>
    /// <param name="value">The value.</param>
    /// <param name="min">The smallest allowed value.</param>
    /// <param name="max">The largest allowed value.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <exception cref="McpException">The value is out of range.</exception>
    public static void CheckRange(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new McpException($"{name} {value} is out of range: it must be {min}..{max}.");
        }
    }

    /// <summary>Checks that a text is given and trims it.</summary>
    /// <param name="value">The text.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <returns>The trimmed text.</returns>
    /// <exception cref="McpException">The text is null, empty or white space.</exception>
    public static string RequireText(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new McpException($"{name} is empty.");
        }

        return value.Trim();
    }

    /// <summary>Checks that an asset path is given and ends in the asset's extension.</summary>
    /// <param name="path">The path.</param>
    /// <param name="extension">The extension, for example ".scene".</param>
    /// <returns>The trimmed path.</returns>
    /// <exception cref="McpException">The path is empty or has another extension.</exception>
    public static string RequireAssetPath(string? path, string extension)
    {
        string given = RequireText(path, "path");
        string actual = Path.GetExtension(given);
        if (!string.Equals(actual, extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new McpException($"path '{given}' must end in {extension}.");
        }

        return given;
    }

    /// <summary>Checks that each component of a vector is finite.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="name">The vector's name, for the message.</param>
    /// <exception cref="McpException">A component is not finite.</exception>
    public static void CheckVector(FlaxVector3 value, string name)
    {
        CheckFinite(value.X, name + ".x");
        CheckFinite(value.Y, name + ".y");
        CheckFinite(value.Z, name + ".z");
    }

    /// <summary>Checks that a length or radius is finite and above 0.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The value's name, for the message.</param>
    /// <exception cref="McpException">The value is not finite or not above 0.</exception>
    public static void CheckPositive(double value, string name)
    {
        CheckFinite(value, name);
        if (value <= 0)
        {
            throw new McpException($"{name} {value} must be above 0.");
        }
    }

    /// <summary>Checks that a value is a finite number.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <exception cref="McpException">The value is infinite or not a number.</exception>
    public static void CheckFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new McpException($"{name} {value} is not a finite number.");
        }
    }
}
