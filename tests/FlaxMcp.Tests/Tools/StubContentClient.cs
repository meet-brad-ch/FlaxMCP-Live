using FlaxMcp.Flax;

namespace FlaxMcp.Tests.Tools;

/// <summary>A content client that records its requests.</summary>
internal sealed class StubContentClient : IFlaxContentEditClient
{
    /// <summary>The path of the last request.</summary>
    public string? Path { get; private set; }

    /// <summary>The new path of the last move.</summary>
    public string? NewPath { get; private set; }

    /// <summary>The recursive flag of the last delete.</summary>
    public bool Recursive { get; private set; }

    /// <summary>The files of the last import.</summary>
    public IReadOnlyList<string>? Files { get; private set; }

    /// <summary>The texture type of the last import.</summary>
    public string? TextureType { get; private set; }

    /// <summary>The job id of the last status request.</summary>
    public string? JobId { get; private set; }

    /// <inheritdoc />
    public Task<FlaxCreatedFolder> CreateFolderAsync(string path, CancellationToken cancellationToken = default)
    {
        Path = path;
        return Task.FromResult(new FlaxCreatedFolder(path));
    }

    /// <inheritdoc />
    public Task<FlaxMovedContent> MoveContentAsync(string path, string newPath, CancellationToken cancellationToken = default)
    {
        Path = path;
        NewPath = newPath;
        return Task.FromResult(new FlaxMovedContent(path, newPath));
    }

    /// <inheritdoc />
    public Task<FlaxDeletedContent> DeleteContentAsync(string path, bool recursive, CancellationToken cancellationToken = default)
    {
        Path = path;
        Recursive = recursive;
        return Task.FromResult(new FlaxDeletedContent(path, 1));
    }

    /// <inheritdoc />
    public Task<FlaxImportJob> ImportAssetsAsync(
        IReadOnlyList<string> files, string folder, string? textureType, CancellationToken cancellationToken = default)
    {
        Files = files;
        TextureType = textureType;
        Path = folder;
        return Task.FromResult(new FlaxImportJob("job1", files));
    }

    /// <inheritdoc />
    public Task<FlaxImportStatus> GetImportStatusAsync(string jobId, CancellationToken cancellationToken = default)
    {
        JobId = jobId;
        return Task.FromResult(new FlaxImportStatus(jobId, true, [], []));
    }

    /// <inheritdoc />
    public Task<FlaxImportJob> ReimportAsync(string path, CancellationToken cancellationToken = default)
    {
        Path = path;
        return Task.FromResult(new FlaxImportJob("job2", [path]));
    }
}
