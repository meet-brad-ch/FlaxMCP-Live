namespace FlaxMcp.Flax;

/// <summary>A new folder below Content.</summary>
/// <param name="Path">The folder's absolute path.</param>
public sealed record FlaxCreatedFolder(string Path);

/// <summary>An asset or folder at its new path.</summary>
/// <param name="OldPath">The absolute path before the move.</param>
/// <param name="Path">The absolute path after the move.</param>
public sealed record FlaxMovedContent(string OldPath, string Path);

/// <summary>A deleted asset or folder.</summary>
/// <param name="Path">The deleted item's absolute path.</param>
/// <param name="Deleted">The number of deleted items: the item and, for a folder, everything below it.</param>
public sealed record FlaxDeletedContent(string Path, int Deleted);

/// <summary>A started import or reimport.</summary>
/// <param name="JobId">The id for <c>editor_import_status</c>.</param>
/// <param name="Files">The absolute source files.</param>
public sealed record FlaxImportJob(string JobId, IReadOnlyList<string> Files);

/// <summary>The result of one imported file.</summary>
/// <param name="Source">The source file's absolute path.</param>
/// <param name="Asset">The asset's path, also for a failed import.</param>
/// <param name="Failed">The import failed: the editor's log has the reason.</param>
public sealed record FlaxImportResult(string Source, string? Asset, bool Failed);

/// <summary>The state of an import job.</summary>
/// <param name="JobId">The job's id.</param>
/// <param name="Done">Every file has a result.</param>
/// <param name="Pending">The source files without a result yet.</param>
/// <param name="Results">The results so far.</param>
public sealed record FlaxImportStatus(
    string JobId, bool Done, IReadOnlyList<string> Pending, IReadOnlyList<FlaxImportResult> Results);
