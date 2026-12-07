using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FlaxEditor.Content;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>
/// The content tools: folders, moves, deletes, imports and reimports, all through the editor's content database. Each
/// tool checks the cases that the editor answers with a message box, which blocks every later request.
/// </summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The import jobs of this plugin generation, by id. A script reload ends them.</summary>
    private static readonly ConcurrentDictionary<string, ImportJob> ImportJobs = new(StringComparer.Ordinal);

    /// <summary>The longest wait for a content change to reach the disk and the content database, in milliseconds.</summary>
    private const int ContentChangeTimeoutMilliseconds = 4000;

    /// <summary>One import or reimport: the source files that it waits for and the result of each.</summary>
    private sealed class ImportJob
    {
        /// <summary>Guards <see cref="Pending"/> and <see cref="Results"/>: the editor reports from its import thread.</summary>
        private readonly object _lock = new();

        /// <summary>Starts a job.</summary>
        /// <param name="id">The job's id.</param>
        /// <param name="sources">The absolute source files.</param>
        public ImportJob(string id, IEnumerable<string> sources)
        {
            Id = id;
            Pending = new HashSet<string>(sources, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>The job's id.</summary>
        public string Id { get; }

        /// <summary>The source files that have not reported yet.</summary>
        private HashSet<string> Pending { get; }

        /// <summary>The reported files: source, asset path, failed.</summary>
        private List<object> Results { get; } = new();

        /// <summary>Takes the editor's report of one imported file. The handler of ImportFileEnd.</summary>
        /// <param name="entry">The file's import entry.</param>
        /// <param name="failed">The import failed.</param>
        public void OnFileEnd(IFileEntryAction entry, bool failed)
        {
            string source = Path.GetFullPath(entry.SourceUrl);
            lock (_lock)
            {
                if (!Pending.Remove(source))
                {
                    return;
                }

                Results.Add(new { source, asset = entry.ResultUrl, failed });
            }
        }

        /// <summary>The job's state.</summary>
        /// <returns>The id, whether every file reported, the files that have not, and the results.</returns>
        public object BuildStatus()
        {
            lock (_lock)
            {
                bool done = Pending.Count == 0;
                string[] pending = Pending.ToArray();
                object[] results = Results.ToArray();
                return new { jobId = Id, done, pending, results };
            }
        }

        /// <summary>Tells whether every file reported.</summary>
        /// <returns>True when no file is pending.</returns>
        public bool IsDone()
        {
            lock (_lock)
            {
                return Pending.Count == 0;
            }
        }
    }

    /// <summary>Creates a folder below Content and waits until the content database knows it.</summary>
    /// <param name="path">The folder's path, absolute below Content or relative to Content.</param>
    /// <returns>The folder's absolute path.</returns>
    /// <exception cref="ArgumentException">The path is outside Content, or a file or folder is there.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static async Task<object> CreateFolderAsync(string path)
    {
        string full = RequireBelowContent(path);
        if (Directory.Exists(full) || File.Exists(full))
        {
            throw new ArgumentException($"A file or folder is at '{full}' already.");
        }

        await InvokeOnUpdateAsync(() => WriteFolder(full));
        await WaitForContentEntryAsync(full);
        return new { path = full };
    }

    /// <summary>Creates the folder and asks the content database to look for it. Main thread only.</summary>
    /// <param name="full">The folder's absolute path.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static object WriteFolder(string full)
    {
        RequireContentEditable();
        Directory.CreateDirectory(full);
        RefreshContentDatabase();
        return new object();
    }

    /// <summary>Moves an asset or folder through the content database and waits until it is at the new path.</summary>
    /// <param name="path">The item's path, absolute below Content or relative to Content.</param>
    /// <param name="newPath">The new path, absolute below Content or relative to Content.</param>
    /// <returns>The old and the new path.</returns>
    /// <exception cref="ArgumentException">A path is outside Content, the target exists, or its folder is missing.</exception>
    /// <exception cref="FileNotFoundException">No item is at the path.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static async Task<object> MoveContentAsync(string path, string newPath)
    {
        string source = RequireBelowContent(path);
        string target = RequireBelowContent(newPath);
        if (Directory.Exists(target) || File.Exists(target))
        {
            throw new ArgumentException($"A file or folder is at '{target}' already.");
        }

        await InvokeOnUpdateAsync(() => MoveContentItem(source, target));
        await WaitForContentEntryAsync(target);
        return new { oldPath = source, path = target };
    }

    /// <summary>Checks the move's target folder and moves the item. Main thread only.</summary>
    /// <param name="source">The item's absolute path.</param>
    /// <param name="target">The new absolute path.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    /// <exception cref="ArgumentException">The target's folder is not known to the content database.</exception>
    /// <exception cref="FileNotFoundException">No item is at the path.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static object MoveContentItem(string source, string target)
    {
        RequireContentEditable();
        FlaxEditor.Modules.ContentDatabaseModule database = FlaxEditor.Editor.Instance.ContentDatabase;
        ContentItem item = RequireContentItem(source);
        string targetFolder = Path.GetDirectoryName(target)!;
        if (database.Find(targetFolder) is not ContentFolder)
        {
            throw new ArgumentException($"The target folder '{targetFolder}' does not exist: create it with content_create_folder.");
        }

        database.Move(item, target);
        return new object();
    }

    /// <summary>Deletes an asset or folder through the content database and waits until it is gone from the disk.</summary>
    /// <param name="path">The item's path, absolute below Content or relative to Content.</param>
    /// <param name="recursive">Delete a folder that has content.</param>
    /// <returns>The path and the number of items deleted.</returns>
    /// <exception cref="ArgumentException">The path is outside Content, or it is the Content folder.</exception>
    /// <exception cref="FileNotFoundException">No item is at the path.</exception>
    /// <exception cref="InvalidOperationException">The folder has content and recursive is false, or the editor cannot edit content now.</exception>
    /// <exception cref="TimeoutException">The file or folder stayed on the disk.</exception>
    private static async Task<object> DeleteContentAsync(string path, bool recursive)
    {
        string full = RequireBelowContent(path);
        int deleted = (int)await InvokeOnUpdateAsync(() => DeleteContentItem(full, recursive));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < ContentChangeTimeoutMilliseconds)
        {
            bool gone = !File.Exists(full) && !Directory.Exists(full);
            if (gone)
            {
                return new { path = full, deleted };
            }

            await Task.Delay(ScenePollMilliseconds);
        }

        throw new TimeoutException($"'{full}' was still on the disk {ContentChangeTimeoutMilliseconds} ms after its delete.");
    }

    /// <summary>Checks the item and deletes it. Main thread only.</summary>
    /// <param name="full">The item's absolute path.</param>
    /// <param name="recursive">Delete a folder that has content.</param>
    /// <returns>The number of items deleted, the item included.</returns>
    /// <exception cref="FileNotFoundException">No item is at the path.</exception>
    /// <exception cref="InvalidOperationException">The folder has content and recursive is false, or the editor cannot edit content now.</exception>
    private static object DeleteContentItem(string full, bool recursive)
    {
        RequireContentEditable();
        ContentItem item = RequireContentItem(full);
        int count = CountContentItems(item);
        if (count > 1 && !recursive)
        {
            throw new InvalidOperationException(
                $"The folder '{full}' holds {count - 1} item(s): set recursive to true to delete them with it.");
        }

        FlaxEditor.Editor.Instance.ContentDatabase.Delete(item, true);
        return count;
    }

    /// <summary>Counts an item and, for a folder, everything below it.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The number of items.</returns>
    private static int CountContentItems(ContentItem item)
    {
        if (item is not ContentFolder folder)
        {
            return 1;
        }

        int count = 1;
        var below = new Stack<ContentItem>(folder.Children);
        while (below.Count > 0)
        {
            ContentItem next = below.Pop();
            count++;
            if (next is ContentFolder subFolder)
            {
                foreach (ContentItem child in subFolder.Children)
                {
                    below.Push(child);
                }
            }
        }

        return count;
    }

    /// <summary>Starts the import of files into a folder below Content and returns a job id at once.</summary>
    /// <param name="root">The request, with the params files (array of absolute paths) and folder.</param>
    /// <returns>The job id and the source files.</returns>
    /// <exception cref="ArgumentException">No file is given, a file is missing, or the folder is outside Content or unknown.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static Task<object> ImportAssetsAsync(JsonElement root)
    {
        string[] files = ReadImportFiles(root);
        string folderParam = RequireParam(root, "folder");
        string folder = RequireBelowContent(folderParam);
        string? textureType = OptionalParam(root, "textureType");
        object? settings = BuildTextureSettings(textureType);
        return InvokeOnUpdateAsync(() => StartImport(files, folder, settings));
    }

    /// <summary>Reads and checks the files of an import request.</summary>
    /// <param name="root">The request.</param>
    /// <returns>The files' absolute paths.</returns>
    /// <exception cref="ArgumentException">The array is missing or empty, or a file is missing.</exception>
    private static string[] ReadImportFiles(JsonElement root)
    {
        bool found = TryGetOptionalParam(root, "files", out JsonElement array);
        bool isArray = found && array.ValueKind == JsonValueKind.Array;
        if (!isArray || array.GetArrayLength() == 0)
        {
            throw new ArgumentException("params.files must be a non-empty array of file paths.");
        }

        var files = new List<string>();
        foreach (JsonElement file in array.EnumerateArray())
        {
            string given = file.GetString() ?? "";
            string full = Path.GetFullPath(given);
            files.Add(full);
        }

        string[] missing = files.Where(file => !File.Exists(file)).ToArray();
        if (missing.Length > 0)
        {
            string names = string.Join(", ", missing);
            throw new ArgumentException($"These files do not exist: {names}.");
        }

        return files.ToArray();
    }

    /// <summary>Starts the import. Main thread only.</summary>
    /// <param name="files">The files' absolute paths.</param>
    /// <param name="folder">The target folder's absolute path.</param>
    /// <param name="settings">The texture import settings, or null for the defaults.</param>
    /// <returns>The job id and the source files.</returns>
    /// <exception cref="ArgumentException">The content database does not know the folder.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static object StartImport(string[] files, string folder, object? settings)
    {
        RequireContentEditable();
        if (FlaxEditor.Editor.Instance.ContentDatabase.Find(folder) is not ContentFolder target)
        {
            throw new ArgumentException($"The folder '{folder}' does not exist: create it with content_create_folder.");
        }

        ImportJob job = StartImportJob(files);
        foreach (string file in files)
        {
            // The texture import takes the settings; another importer ignores them and keeps its defaults.
            FlaxEditor.Editor.Instance.ContentImporting.Import(file, target, true, settings);
        }

        return new { jobId = job.Id, files };
    }

    /// <summary>The texture import settings of a texture type: the engine's defaults with the type, sRGB for color.</summary>
    /// <param name="textureType">The type's name (TextureFormatType), or null.</param>
    /// <returns>The settings, or null for the defaults.</returns>
    /// <exception cref="ArgumentException">The type's name is unknown.</exception>
    private static object? BuildTextureSettings(string? textureType)
    {
        if (textureType is null)
        {
            return null;
        }

        bool known = Enum.TryParse(textureType, false, out TextureFormatType type);
        if (!known || type == TextureFormatType.Unknown)
        {
            throw new ArgumentException($"The texture type '{textureType}' is unknown.");
        }

        FlaxEngine.Tools.TextureTool.Options options = FlaxEngine.Tools.TextureTool.Options.Default;
        options.Type = type;
        // The editor's own guess for a color image is sRGB (TextureImportEntry); the other types are linear data.
        options.sRGB = type == TextureFormatType.ColorRGB || type == TextureFormatType.ColorRGBA;
        return options;
    }

    /// <summary>Imports an asset again from its source file and returns a job id at once.</summary>
    /// <param name="path">The asset's path, absolute below Content or relative to Content.</param>
    /// <returns>The job id and the source file.</returns>
    /// <exception cref="ArgumentException">The path is outside Content, or the asset has no source file or it is missing.</exception>
    /// <exception cref="FileNotFoundException">No asset is at the path.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static Task<object> ReimportAsync(string path)
    {
        string full = RequireBelowContent(path);
        return InvokeOnUpdateAsync(() => StartReimport(full));
    }

    /// <summary>Checks the asset's source file and starts the reimport. Main thread only.</summary>
    /// <param name="full">The asset's absolute path.</param>
    /// <returns>The job id and the source file.</returns>
    /// <exception cref="ArgumentException">The asset is not imported from a file, or the file is missing.</exception>
    /// <exception cref="FileNotFoundException">No asset is at the path.</exception>
    /// <exception cref="InvalidOperationException">The editor cannot edit content now.</exception>
    private static object StartReimport(string full)
    {
        RequireContentEditable();
        ContentItem item = RequireContentItem(full);
        if (item is not BinaryAssetItem asset)
        {
            throw new ArgumentException($"The asset '{full}' is not imported from a file.");
        }

        // GetImportPath returns true when it fails: the asset has no source file.
        bool noSource = asset.GetImportPath(out string source);
        if (noSource)
        {
            throw new ArgumentException($"The asset '{full}' has no source file to import again.");
        }

        if (!File.Exists(source))
        {
            throw new ArgumentException($"The source file '{source}' of '{full}' does not exist.");
        }

        string sourceFull = Path.GetFullPath(source);
        ImportJob job = StartImportJob([sourceFull]);
        FlaxEditor.Editor.Instance.ContentImporting.Reimport(asset, null, true);
        string[] files = [sourceFull];
        return new { jobId = job.Id, files };
    }

    /// <summary>Registers an import job and subscribes it to the editor's import reports. Main thread only.</summary>
    /// <param name="sources">The absolute source files.</param>
    /// <returns>The job.</returns>
    private static ImportJob StartImportJob(IEnumerable<string> sources)
    {
        string id = Guid.NewGuid().ToString("N");
        var job = new ImportJob(id, sources);
        ImportJobs[id] = job;
        FlaxEditor.Editor.Instance.ContentImporting.ImportFileEnd += job.OnFileEnd;
        return job;
    }

    /// <summary>The state of an import job; a finished job stops listening to the editor's reports.</summary>
    /// <param name="jobId">The job's id.</param>
    /// <returns>The id, whether every file reported, the files that have not, and the results.</returns>
    /// <exception cref="ArgumentException">No job has the id.</exception>
    private static Task<object> GetImportStatusAsync(string jobId)
    {
        if (!ImportJobs.TryGetValue(jobId, out ImportJob? job))
        {
            throw new ArgumentException($"No import job has the id '{jobId}'. A script reload ends the import jobs.");
        }

        return InvokeOnUpdateAsync(() =>
        {
            if (job.IsDone())
            {
                FlaxEditor.Editor.Instance.ContentImporting.ImportFileEnd -= job.OnFileEnd;
            }

            return job.BuildStatus();
        });
    }

    /// <summary>Checks that the editor can edit content now. Main thread only.</summary>
    /// <exception cref="InvalidOperationException">The editor cannot edit content: it builds, changes scenes, loads or closes.</exception>
    private static void RequireContentEditable()
    {
        if (!FlaxEditor.Editor.Instance.StateMachine.CurrentState.CanEditContent)
        {
            throw new InvalidOperationException("The editor cannot edit content now: it builds lighting or scenes, changes scenes, loads or closes.");
        }
    }

    /// <summary>The content database's item at a path. Main thread only.</summary>
    /// <param name="full">The absolute path.</param>
    /// <returns>The item.</returns>
    /// <exception cref="FileNotFoundException">The content database has no item at the path.</exception>
    private static ContentItem RequireContentItem(string full)
    {
        ContentItem? item = FlaxEditor.Editor.Instance.ContentDatabase.Find(full);
        if (item is null)
        {
            throw new FileNotFoundException($"No asset or folder is at '{full}'.");
        }

        return item;
    }

    /// <summary>Makes a path absolute and checks that it lies below the project's Content folder.</summary>
    /// <param name="path">The path, absolute below Content or relative to Content.</param>
    /// <returns>The absolute path.</returns>
    /// <exception cref="ArgumentException">The path is the Content folder itself or lies outside it.</exception>
    private static string RequireBelowContent(string path)
    {
        string content = Path.GetFullPath(Globals.ProjectContentFolder);
        string combined = ContentPath(path);
        string full = Path.GetFullPath(combined).TrimEnd(Path.DirectorySeparatorChar);
        if (!full.StartsWith(content + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The path '{full}' is not below the project's Content folder.");
        }

        return full;
    }
}
