namespace FlaxMcp.Flax;

/// <summary>The content changes through the editor's content database: folders, moves, deletes, imports, reimports.</summary>
public interface IFlaxContentEditClient
{
    /// <summary>Creates a folder below Content.</summary>
    /// <param name="path">The folder's path, absolute below Content or relative to Content.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The folder.</returns>
    Task<FlaxCreatedFolder> CreateFolderAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Moves an asset or folder.</summary>
    /// <param name="path">The item's path, absolute below Content or relative to Content.</param>
    /// <param name="newPath">The new path, absolute below Content or relative to Content.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The old and the new path.</returns>
    Task<FlaxMovedContent> MoveContentAsync(string path, string newPath, CancellationToken cancellationToken = default);

    /// <summary>Deletes an asset or folder.</summary>
    /// <param name="path">The item's path, absolute below Content or relative to Content.</param>
    /// <param name="recursive">Delete a folder that has content.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The path and the number of deleted items.</returns>
    Task<FlaxDeletedContent> DeleteContentAsync(string path, bool recursive, CancellationToken cancellationToken = default);

    /// <summary>Starts the import of files into a folder below Content.</summary>
    /// <param name="files">The source files' absolute paths.</param>
    /// <param name="folder">The target folder, absolute below Content or relative to Content.</param>
    /// <param name="textureType">The texture type of the texture files, or null for the engine's defaults.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The job.</returns>
    Task<FlaxImportJob> ImportAssetsAsync(
        IReadOnlyList<string> files, string folder, string? textureType, CancellationToken cancellationToken = default);

    /// <summary>Reads the state of an import job.</summary>
    /// <param name="jobId">The job's id.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The job's state.</returns>
    Task<FlaxImportStatus> GetImportStatusAsync(string jobId, CancellationToken cancellationToken = default);

    /// <summary>Starts the import of an asset again from its source file.</summary>
    /// <param name="path">The asset's path, absolute below Content or relative to Content.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The job.</returns>
    Task<FlaxImportJob> ReimportAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>The content requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxContentEditClient
{
    /// <inheritdoc />
    public Task<FlaxCreatedFolder> CreateFolderAsync(string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxCreatedFolder>(RequireHandshake(), "create_folder", new { path }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxMovedContent> MoveContentAsync(string path, string newPath, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxMovedContent>(RequireHandshake(), "move_content", new { path, newPath }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxDeletedContent> DeleteContentAsync(string path, bool recursive, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxDeletedContent>(RequireHandshake(), "delete_content", new { path, recursive }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxImportJob> ImportAssetsAsync(
        IReadOnlyList<string> files, string folder, string? textureType, CancellationToken cancellationToken = default)
    {
        var parameters = new { files, folder, textureType };
        return CallAsync<FlaxImportJob>(RequireHandshake(), "import_assets", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxImportStatus> GetImportStatusAsync(string jobId, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxImportStatus>(RequireHandshake(), "import_status", new { jobId }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxImportJob> ReimportAsync(string path, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxImportJob>(RequireHandshake(), "reimport", new { path }, cancellationToken);
    }
}
