namespace PhotoCropper.Core.Workspace;

/// <summary>What to do when the project's folder already exists in the archive.</summary>
public enum ArchiveConflictMode
{
    /// <summary>Copy new and changed files into the existing folder; files already there are kept.</summary>
    Update,

    /// <summary>Copy into a new folder next to it, named "Name (2)", "Name (3)"...</summary>
    NewFolder
}

/// <summary>A project's finished photos and where they would go in the archive.</summary>
/// <param name="ProjectDirectory">The project folder.</param>
/// <param name="ArchiveRoot">The archive folder the project's folder is made in.</param>
/// <param name="FolderName">The name of the project's folder in the archive.</param>
/// <param name="Files">The files in the project's Final folder, in name order.</param>
/// <param name="StalePhotoCount">Photos whose final file is missing or out of date (not exported since the last change).</param>
public sealed record ArchivePlan(
    string ProjectDirectory,
    string ArchiveRoot,
    string FolderName,
    IReadOnlyList<string> Files,
    int StalePhotoCount)
{
    public string TargetDirectory => Path.Combine(ArchiveRoot, FolderName);

    public bool TargetExists => Directory.Exists(TargetDirectory);
}

/// <summary>The outcome of copying a project into the archive.</summary>
/// <param name="TargetDirectory">The folder the photos were copied to.</param>
/// <param name="Copied">Files copied (new or changed).</param>
/// <param name="Unchanged">Files skipped because the archive already had the same file.</param>
/// <param name="Failed">Files that could not be copied.</param>
public sealed record ArchiveResult(string TargetDirectory, int Copied, int Unchanged, int Failed);

/// <summary>
/// Copies a project's finished photos (its Final folder) into an archive folder, as a folder named after the
/// project. The project itself is only read, never changed.
/// </summary>
public static class ProjectArchiveService
{
    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    /// <summary>The archive folder name a project gets by default: the project folder's own name.</summary>
    public static string DefaultFolderName(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        return Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectDirectory)));
    }

    /// <summary>True when <paramref name="name"/> can be used as a single folder name.</summary>
    public static bool IsValidFolderName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.IndexOfAny(InvalidNameChars) < 0 &&
        name.Trim() is not ("." or "..") &&
        name == name.Trim();

    /// <summary>True when <paramref name="archiveRoot"/> is the project folder or inside it, where archiving makes no sense.</summary>
    public static bool IsInsideProject(string projectDirectory, string archiveRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(archiveRoot);
        string project = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectDirectory)) + Path.DirectorySeparatorChar;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(archiveRoot)) + Path.DirectorySeparatorChar;
        return root.StartsWith(project, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>The project's finished photos to archive: the files of its Final folder, without hidden or temporary files.</summary>
    public static IReadOnlyList<string> GetFinalFiles(string projectDirectory)
    {
        string finalDir = ProjectWorkspaceService.GetFinalDirectory(projectDirectory);
        if (!Directory.Exists(finalDir)) return [];

        return new DirectoryInfo(finalDir).EnumerateFiles()
            .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 &&
                        !f.Name.StartsWith('.', StringComparison.Ordinal) &&
                        !f.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.FullName)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Plans archiving a project into <paramref name="archiveRoot"/>, under <paramref name="folderName"/> (by default
    /// the project's folder name). Reads the project without changing it.
    /// </summary>
    public static ArchivePlan Plan(string projectDirectory, string archiveRoot, string? folderName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(archiveRoot);

        string name = folderName ?? DefaultFolderName(projectDirectory);
        if (!IsValidFolderName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid folder name.", nameof(folderName));
        }
        if (IsInsideProject(projectDirectory, archiveRoot))
        {
            throw new ArgumentException("The archive folder can't be inside the project.", nameof(archiveRoot));
        }

        var session = ProjectWorkspaceService.PeekSession(projectDirectory);
        int stale = session?.Version == WorkspaceSessionState.CurrentVersion
            ? session.Photos.Count(p => p.IsFinalStale)
            : 0;

        return new ArchivePlan(
            Path.GetFullPath(projectDirectory),
            Path.GetFullPath(archiveRoot),
            name,
            GetFinalFiles(projectDirectory),
            stale);
    }

    /// <summary>
    /// Copies the plan's files into the archive. With <see cref="ArchiveConflictMode.Update"/> an existing folder is
    /// filled in: files it already has unchanged (same size and time) are skipped, changed ones are replaced, and
    /// nothing in it is deleted. With <see cref="ArchiveConflictMode.NewFolder"/> an existing folder is left alone and
    /// a new "Name (n)" folder is made. Each file is written to a temporary name first, so a stopped copy never
    /// leaves a half-written photo under its real name.
    /// </summary>
    /// <param name="progress">Receives the number of files done so far.</param>
    public static ArchiveResult Copy(
        ArchivePlan plan,
        ArchiveConflictMode mode,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        string target = mode == ArchiveConflictMode.NewFolder
            ? UniqueDirectoryPath(plan.TargetDirectory)
            : plan.TargetDirectory;
        Directory.CreateDirectory(target);

        int copied = 0, unchanged = 0, failed = 0, done = 0;
        foreach (string source in plan.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string destination = Path.Combine(target, Path.GetFileName(source));
            try
            {
                var sourceInfo = new FileInfo(source);
                if (IsSameFile(sourceInfo, new FileInfo(destination)))
                {
                    unchanged++;
                }
                else
                {
                    CopyFile(sourceInfo, destination);
                    copied++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not archive '{source}': {ex.Message}");
                failed++;
            }
            progress?.Report(++done);
        }

        return new ArchiveResult(target, copied, unchanged, failed);
    }

    private static bool IsSameFile(FileInfo source, FileInfo destination) =>
        destination.Exists &&
        destination.Length == source.Length &&
        destination.LastWriteTimeUtc == source.LastWriteTimeUtc;

    private static void CopyFile(FileInfo source, string destination)
    {
        string temp = destination + ".tmp";
        try
        {
            File.Copy(source.FullName, temp, overwrite: true);
            // Keep the photo's own time, so the next update can tell it hasn't changed.
            File.SetLastWriteTimeUtc(temp, source.LastWriteTimeUtc);
            File.Move(temp, destination, overwrite: true);
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not delete '{path}': {ex.Message}");
        }
    }

    private static string UniqueDirectoryPath(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path)) return path;
        for (int n = 2; ; n++)
        {
            string candidate = $"{path} ({n})";
            if (!Directory.Exists(candidate) && !File.Exists(candidate)) return candidate;
        }
    }
}
