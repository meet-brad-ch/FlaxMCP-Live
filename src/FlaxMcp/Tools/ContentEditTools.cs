using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>
/// The content changes of the live editor: folders, moves, deletes and reimports, all through the editor's content
/// database, which keeps the asset ids and the references.
/// </summary>
[McpServerToolType]
public sealed class ContentEditTools
{
    /// <summary>The bridge client that changes the content.</summary>
    private readonly IFlaxContentEditClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Changes the content through the bridge.</param>
    public ContentEditTools(IFlaxContentEditClient client)
    {
        _client = client;
    }

    /// <summary>Creates a folder below Content.</summary>
    /// <param name="path">The folder's path, absolute below Content or relative to Content.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="McpException">The path is empty.</exception>
    [McpServerTool(Name = "content_create_folder", UseStructuredContent = true)]
    [Description(
        "Creates a folder below the project's Content folder in the live editor and returns when the editor's content " +
        "database knows it. The path must be new."
    )]
    public Task<FlaxCreatedFolder> CreateFolderAsync(
        [Description("New folder path below Content, for example Textures/Rocks.")] string path,
        CancellationToken cancellationToken = default)
    {
        string folder = ToolArgumentChecks.RequireText(path, nameof(path));
        return _client.CreateFolderAsync(folder, cancellationToken);
    }

    /// <summary>Moves an asset or folder.</summary>
    /// <param name="path">The item's path.</param>
    /// <param name="newPath">The new path.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The old and the new path.</returns>
    /// <exception cref="McpException">A path is empty.</exception>
    [McpServerTool(Name = "content_move", UseStructuredContent = true)]
    [Description(
        "Moves or renames an asset or folder below Content through the editor's content database. The asset ids " +
        "and the references stay. Both paths are below Content, with the file name and extension. The target " +
        "must not exist, and its folder must exist."
    )]
    public Task<FlaxMovedContent> MoveContentAsync(
        [Description("The item's path below Content, for example Materials/Rock.flax.")] string path,
        [Description("The new path below Content, for example Materials/Old/Rock.flax.")] string newPath,
        CancellationToken cancellationToken = default)
    {
        string source = ToolArgumentChecks.RequireText(path, nameof(path));
        string target = ToolArgumentChecks.RequireText(newPath, nameof(newPath));
        return _client.MoveContentAsync(source, target, cancellationToken);
    }

    /// <summary>Deletes an asset or folder.</summary>
    /// <param name="path">The item's path.</param>
    /// <param name="recursive">Delete a folder that has content.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The path and the number of deleted items.</returns>
    /// <exception cref="McpException">The path is empty.</exception>
    [McpServerTool(Name = "content_delete", UseStructuredContent = true)]
    [Description(
        "Deletes an asset or folder below Content through the editor's content database and returns when its file is " +
        "gone. A folder with content needs recursive=true. The Content folder itself is refused. " +
        "There is no undo."
    )]
    public Task<FlaxDeletedContent> DeleteContentAsync(
        [Description("The item's path below Content.")] string path,
        [Description("Delete a folder that has content, with everything in it.")] bool recursive = false,
        CancellationToken cancellationToken = default)
    {
        string item = ToolArgumentChecks.RequireText(path, nameof(path));
        return _client.DeleteContentAsync(item, recursive, cancellationToken);
    }

    /// <summary>Starts the import of an asset again from its source file.</summary>
    /// <param name="path">The asset's path.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The job for <c>editor_import_status</c>.</returns>
    /// <exception cref="McpException">The path is empty.</exception>
    [McpServerTool(Name = "content_reimport", UseStructuredContent = true)]
    [Description(
        "Imports an asset again from its source file (a texture, model or audio file that changed) and returns a " +
        "job id at once. editor_import_status gives the result. Fails when the asset has no source file or the " +
        "file is missing."
    )]
    public Task<FlaxImportJob> ReimportAsync(
        [Description("The asset's path below Content.")] string path,
        CancellationToken cancellationToken = default)
    {
        string asset = ToolArgumentChecks.RequireText(path, nameof(path));
        return _client.ReimportAsync(asset, cancellationToken);
    }
}
