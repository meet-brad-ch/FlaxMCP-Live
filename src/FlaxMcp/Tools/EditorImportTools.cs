using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// The import of files into the live editor: a start that returns at once, and a status, because an import can take
/// longer than one request has.
/// </summary>
[McpServerToolType]
public sealed class EditorImportTools
{
    /// <summary>The texture types of the engine (TextureFormatType), without Unknown.</summary>
    private static readonly string[] TextureTypes = ["ColorRGB", "ColorRGBA", "NormalMap", "GrayScale", "HdrRGBA", "HdrRGB"];

    /// <summary>The bridge client that imports the files.</summary>
    private readonly IFlaxContentEditClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Imports the files through the bridge.</param>
    public EditorImportTools(IFlaxContentEditClient client)
    {
        _client = client;
    }

    /// <summary>Starts the import of files into a folder below Content.</summary>
    /// <param name="files">The source files' absolute paths.</param>
    /// <param name="folder">The target folder.</param>
    /// <param name="textureType">The texture type of the texture files, or null for the engine's defaults.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The job for <c>editor_import_status</c>.</returns>
    /// <exception cref="McpException">No file is given, a path is empty, the folder is empty, or the type is unknown.</exception>
    [McpServerTool(Name = "editor_import_assets", UseStructuredContent = true)]
    [Description(
        "Starts the import of files (textures, models, audio and others) into a folder below Content and returns " +
        "a job id at once. The import uses the editor's default import settings and shows no dialogs. Poll " +
        "editor_import_status until done. The files must exist. The folder must exist (content_create_folder). " +
        "textureType sets the type of the texture files: ColorRGB (the engine's default, no alpha), ColorRGBA " +
        "(keeps alpha), NormalMap, GrayScale, HdrRGBA or HdrRGB. The color types are imported as sRGB. Files " +
        "that are not textures keep their defaults."
    )]
    public Task<FlaxImportJob> ImportAssetsAsync(
        [Description("Absolute paths of the files to import.")] IReadOnlyList<string> files,
        [Description("Target folder below Content, for example Textures.")] string folder,
        [Description(
            "Texture type: ColorRGB, ColorRGBA, NormalMap, GrayScale, HdrRGBA or HdrRGB. Omit it for the " +
            "defaults.")]
        string? textureType = null,
        CancellationToken cancellationToken = default)
    {
        if (files is null || files.Count == 0)
        {
            throw new McpException("files is empty: give the absolute paths of the files to import.");
        }

        foreach (string file in files)
        {
            ToolArgumentChecks.RequireText(file, nameof(files));
        }

        string target = ToolArgumentChecks.RequireText(folder, nameof(folder));
        if (textureType is not null && !TextureTypes.Contains(textureType))
        {
            string known = string.Join(", ", TextureTypes);
            throw new McpException($"textureType '{textureType}' is unknown: use one of {known}.");
        }

        return _client.ImportAssetsAsync(files, target, textureType, cancellationToken);
    }

    /// <summary>Reads the state of an import job.</summary>
    /// <param name="jobId">The job's id.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The job's state.</returns>
    /// <exception cref="McpException">The job id is empty.</exception>
    [McpServerTool(Name = "editor_import_status", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the state of an import job from editor_import_assets or content_reimport. done is true when " +
        "every file has a result. Also returns the files still pending, and for each finished file its asset " +
        "path and whether it failed. The editor's log (logs_errors) gives the reason of a failure. A script " +
        "reload ends the jobs."
    )]
    public Task<FlaxImportStatus> GetImportStatusAsync(
        [Description("The job id.")] string jobId,
        CancellationToken cancellationToken = default)
    {
        string id = ToolArgumentChecks.RequireText(jobId, nameof(jobId));
        return _client.GetImportStatusAsync(id, cancellationToken);
    }
}
