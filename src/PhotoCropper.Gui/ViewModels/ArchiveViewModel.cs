using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;

namespace PhotoCropper.Gui.ViewModels;

/// <summary>What the archive window needs from outside: a folder picker, the file browser and the saved settings.</summary>
internal interface IArchiveHost
{
    /// <summary>Asks for a folder; null when cancelled.</summary>
    Task<string?> PickFolderAsync(string title);

    void OpenFolder(string path);

    /// <summary>The archive folder used last time (saved with the settings).</summary>
    string? ArchiveDirectory { get; set; }

    /// <summary>When and where a project was last sent to the archive, or null if it never was.</summary>
    ArchiveRecord? GetArchiveRecord(string projectFolder);

    void RecordArchived(string projectFolder, ArchiveRecord record);
}

/// <summary>The answer to "this project's folder is already in the archive".</summary>
internal enum ArchiveConflictChoice
{
    Update,
    NewFolder,
    Skip
}

/// <summary>One project in the archive window: its finished photos and the folder name it gets in the archive.</summary>
internal sealed partial class ArchiveProjectItem : ObservableObject
{
    private ArchiveProjectItem(string folder, int photoCount, int staleCount, ArchiveRecord? lastArchive)
    {
        Folder = folder;
        Name = ProjectArchiveService.DefaultFolderName(folder);
        FolderName = Name;
        PhotoCount = photoCount;
        StaleCount = staleCount;
        LastArchive = lastArchive;
    }

    public string Folder { get; }
    public string Name { get; }
    public int PhotoCount { get; }

    /// <summary>Photos changed since their last export (or never exported): they are not in Final yet.</summary>
    public int StaleCount { get; }

    public bool HasPhotos => PhotoCount > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    [NotifyPropertyChangedFor(nameof(IsArchived))]
    public partial ArchiveRecord? LastArchive { get; set; }

    public bool IsArchived => LastArchive != null;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>The name of the project's folder in the archive; the project's own name unless changed.</summary>
    [ObservableProperty]
    public partial string FolderName { get; set; }

    /// <summary>What happened to it in the last run ("12 photos copied", "Skipped"...).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string Status { get; set; } = string.Empty;

    public bool HasStatus => Status.Length > 0;

    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    /// <summary>"42 finished photos · archived 30/11/2026".</summary>
    public string Details
    {
        get
        {
            string photos = HasPhotos
                ? LocalizationService.Format(ResourceKeys.LblArchivePhotoCount, "{0} finished photos", PhotoCount)
                : LocalizationService.GetString(ResourceKeys.LblArchiveNoPhotos, "No finished photos yet: export them in Finish first");
            return LastArchive is { } record
                ? photos + " · " + LocalizationService.Format(ResourceKeys.LblArchivedOn, "archived {0}",
                    record.ArchivedUtc.ToLocalTime().ToString("d", CultureInfo.CurrentCulture))
                : photos;
        }
    }

    /// <summary>"3 photos are not exported yet", or empty.</summary>
    public string Warning => StaleCount > 0
        ? LocalizationService.Format(ResourceKeys.LblArchiveStale, "{0} photos are not exported yet and won't be archived", StaleCount)
        : string.Empty;

    public bool HasWarning => StaleCount > 0;

    /// <summary>Looks at a project folder (its Final photos and session), without changing it.</summary>
    internal static ArchiveProjectItem Inspect(string folder, ArchiveRecord? lastArchive)
    {
        int stale = 0;
        var session = ProjectWorkspaceService.PeekSession(folder);
        if (session?.Version == WorkspaceSessionState.CurrentVersion)
        {
            stale = session.Photos.Count(p => p.IsFinalStale);
        }
        return new ArchiveProjectItem(folder, ProjectArchiveService.GetFinalFiles(folder).Count, stale, lastArchive);
    }

    internal void SetStatus(string text, bool isError)
    {
        StatusIsError = isError;
        Status = text;
    }
}

/// <summary>
/// "Send to archive": copies the finished photos (the Final folder) of one or many projects into an archive folder,
/// each in a folder named after its project. Projects are only read. When a project's folder is already in the
/// archive, the user chooses each time: update it, make a new folder, or skip it.
/// </summary>
internal sealed partial class ArchiveViewModel : ObservableObject
{
    private readonly IArchiveHost _host;
    private CancellationTokenSource? _cts;
    private TaskCompletionSource<ArchiveConflictChoice>? _conflict;

    public ArchiveViewModel(IArchiveHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        ArchiveDirectory = host.ArchiveDirectory ?? string.Empty;
    }

    public ObservableCollection<ArchiveProjectItem> Projects { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyPropertyChangedFor(nameof(HasArchiveDirectory))]
    public partial string ArchiveDirectory { get; set; }

    public bool HasArchiveDirectory => !string.IsNullOrWhiteSpace(ArchiveDirectory);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddFromFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChooseArchiveCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsRunning { get; set; }

    public bool IsIdle => !IsRunning;

    /// <summary>Overall progress of a run, 0-100.</summary>
    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string ProgressText { get; set; } = string.Empty;

    /// <summary>The outcome of the last run.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string Summary { get; set; } = string.Empty;

    public bool HasSummary => Summary.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; set; } = string.Empty;

    public bool HasError => Error.Length > 0;

    /// <summary>The folder the last run copied into, for "Open archive folder".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastTarget))]
    public partial string? LastTarget { get; set; }

    public bool HasLastTarget => LastTarget != null;

    /// <summary>The project waiting for an answer because its folder is already in the archive.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConflict))]
    [NotifyPropertyChangedFor(nameof(ConflictText))]
    public partial ArchiveProjectItem? ConflictProject { get; set; }

    public bool HasConflict => ConflictProject != null;

    public string ConflictText => ConflictProject is { } item
        ? LocalizationService.Format(ResourceKeys.MsgArchiveConflict, "The archive already has a folder called '{0}'. What should happen?", item.FolderName)
        : string.Empty;

    /// <summary>Give the same answer for the rest of the run's conflicts.</summary>
    [ObservableProperty]
    public partial bool ApplyToAll { get; set; }

    /// <summary>The run has more projects after this one, so "apply to all" means something.</summary>
    [ObservableProperty]
    public partial bool CanApplyToAll { get; set; }

    public int SelectedCount => Projects.Count(p => p.IsSelected);

    /// <summary>Adds projects to the list (once each), optionally ticked.</summary>
    public void AddProjects(IEnumerable<string> folders, bool select)
    {
        ArgumentNullException.ThrowIfNull(folders);
        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder) || Projects.Any(p => RecentProjects.SameFolder(p.Folder, folder))) continue;
            var item = ArchiveProjectItem.Inspect(folder, _host.GetArchiveRecord(folder));
            Add(item, select && item.HasPhotos);
        }
    }

    private void Add(ArchiveProjectItem item, bool select)
    {
        item.IsSelected = select;
        item.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ArchiveProjectItem.IsSelected))
            {
                OnPropertyChanged(nameof(SelectedCount));
                SendCommand.NotifyCanExecuteChanged();
            }
        };
        Projects.Add(item);
        OnPropertyChanged(nameof(SelectedCount));
        SendCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// The PhotoCropper projects in <paramref name="folder"/>: the folder itself if it is one, otherwise its subfolders
    /// that are, in name order.
    /// </summary>
    internal static IReadOnlyList<string> FindProjects(string folder)
    {
        if (IsProject(folder)) return [folder];
        try
        {
            return [.. Directory.EnumerateDirectories(folder).Where(IsProject).Order(StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsProject(string folder) =>
        Directory.Exists(ProjectWorkspaceService.GetFinalDirectory(folder)) ||
        File.Exists(ProjectWorkspaceService.GetSessionFilePath(folder));

    /// <summary>Adds every project in a chosen folder (e.g. the folder all projects are kept in).</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task AddFromFolder()
    {
        string? folder = await _host.PickFolderAsync(LocalizationService.GetString(ResourceKeys.BtnArchiveAddFolder, "Add projects from a folder…"));
        if (folder == null) return;

        Error = string.Empty;
        var known = Projects.Select(p => p.Folder).ToList();
        // Looking through the folder reads each project's session, so it runs off the UI thread. It takes moments
        // and the window offers no way to stop it, so it isn't cancellable.
        var (projectCount, found) = await Task.Run(() =>
        {
            var projects = FindProjects(folder);
            var items = projects
                .Where(f => !known.Any(k => RecentProjects.SameFolder(k, f)))
                .Select(f => ArchiveProjectItem.Inspect(f, _host.GetArchiveRecord(f)))
                .ToList();
            return (projects.Count, items);
        }, CancellationToken.None);
        if (projectCount == 0)
        {
            Error = LocalizationService.Format(ResourceKeys.MsgArchiveNoProjects, "No PhotoCropper projects were found in '{0}'.", folder);
            return;
        }
        // Ready to send: the ones with photos that haven't been archived yet.
        foreach (var item in found) Add(item, item.HasPhotos && !item.IsArchived);
    }

    /// <summary>Adds one project folder.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task AddProject()
    {
        string? folder = await _host.PickFolderAsync(LocalizationService.GetString(ResourceKeys.BtnArchiveAddProject, "Add a project…"));
        if (folder == null) return;
        Error = string.Empty;
        AddProjects([folder], select: true);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ChooseArchive()
    {
        string? folder = await _host.PickFolderAsync(LocalizationService.GetString(ResourceKeys.LblArchiveFolder, "Archive folder"));
        if (folder == null) return;
        ArchiveDirectory = folder;
        _host.ArchiveDirectory = folder;
        Error = string.Empty;
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in Projects) item.IsSelected = item.HasPhotos;
    }

    [RelayCommand]
    private void SelectNotArchived()
    {
        foreach (var item in Projects) item.IsSelected = item.HasPhotos && !item.IsArchived;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var item in Projects) item.IsSelected = false;
    }

    [RelayCommand]
    private void OpenArchiveFolder()
    {
        string? folder = LastTarget ?? (HasArchiveDirectory ? ArchiveDirectory : null);
        if (folder != null) _host.OpenFolder(folder);
    }

    private bool CanSend() => !IsRunning && HasArchiveDirectory && Projects.Any(p => p.IsSelected);

    /// <summary>Copies each ticked project's finished photos into the archive, one project after another.</summary>
    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task Send()
    {
        string root = ArchiveDirectory;
        var items = Projects.Where(p => p.IsSelected).ToList();
        if (items.Count == 0) return;

        if (!Directory.Exists(root))
        {
            Error = LocalizationService.Format(ResourceKeys.MsgArchiveFolderMissing, "The archive folder '{0}' can't be found. Choose it again.", root);
            return;
        }

        Error = string.Empty;
        Summary = string.Empty;
        LastTarget = null;
        ApplyToAll = false;
        CanApplyToAll = items.Count > 1;
        foreach (var item in items) item.SetStatus(string.Empty, isError: false);

        using var cts = new CancellationTokenSource();
        _cts = cts;
        IsRunning = true;
        int archived = 0, skipped = 0, failed = 0;
        bool cancelled = false;
        ArchiveConflictChoice? remembered = null;
        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                cts.Token.ThrowIfCancellationRequested();
                var item = items[i];
                ProgressText = LocalizationService.Format(ResourceKeys.MsgArchiveCopying, "Copying {0} ({1} of {2})…", item.Name, i + 1, items.Count);
                Progress = 100.0 * i / items.Count;

                switch (await SendOneAsync(item, root, i, items.Count, remembered, cts.Token))
                {
                    case (Outcome.Archived, var choice):
                        archived++;
                        remembered ??= ApplyToAll ? choice : null;
                        break;
                    case (Outcome.Skipped, var choice):
                        skipped++;
                        remembered ??= ApplyToAll ? choice : null;
                        break;
                    default:
                        failed++;
                        break;
                }
            }
            Progress = 100;
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        finally
        {
            ConflictProject = null;
            _conflict = null;
            _cts = null;
            IsRunning = false;
            ProgressText = string.Empty;
        }

        Summary = LocalizationService.Format(ResourceKeys.MsgArchiveSummary, "{0} sent to the archive · {1} skipped · {2} with errors", archived, skipped, failed);
        if (cancelled) Summary += " · " + LocalizationService.GetString(ResourceKeys.MsgArchiveCancelled, "stopped");
    }

    private enum Outcome
    {
        Archived,
        Skipped,
        Failed
    }

    /// <summary>Archives one project; the choice is the answer given to a conflict, if there was one.</summary>
    private async Task<(Outcome, ArchiveConflictChoice?)> SendOneAsync(
        ArchiveProjectItem item, string root, int index, int count, ArchiveConflictChoice? remembered, CancellationToken token)
    {
        string name = item.FolderName.Trim();
        if (!ProjectArchiveService.IsValidFolderName(name))
        {
            item.SetStatus(LocalizationService.GetString(ResourceKeys.MsgProjectNameInvalid, "A project name can't contain \\ / : * ? \" < > |"), isError: true);
            return (Outcome.Failed, null);
        }
        if (ProjectArchiveService.IsInsideProject(item.Folder, root))
        {
            item.SetStatus(LocalizationService.GetString(ResourceKeys.MsgArchiveInsideProject, "The archive folder can't be inside the project."), isError: true);
            return (Outcome.Failed, null);
        }

        var plan = await Task.Run(() => ProjectArchiveService.Plan(item.Folder, root, name), token);
        if (plan.Files.Count == 0)
        {
            item.SetStatus(LocalizationService.GetString(ResourceKeys.LblArchiveNoPhotos, "No finished photos yet: export them in Finish first"), isError: false);
            return (Outcome.Skipped, null);
        }

        var mode = ArchiveConflictMode.Update;
        ArchiveConflictChoice? choice = null;
        if (plan.TargetExists)
        {
            choice = remembered ?? await AskConflictAsync(item, token);
            if (choice == ArchiveConflictChoice.Skip)
            {
                item.SetStatus(LocalizationService.GetString(ResourceKeys.MsgArchiveSkipped, "Skipped"), isError: false);
                return (Outcome.Skipped, choice);
            }
            if (choice == ArchiveConflictChoice.NewFolder) mode = ArchiveConflictMode.NewFolder;
        }

        var progress = new Progress<int>(done => Progress = 100.0 * (index + (double)done / plan.Files.Count) / count);
        ArchiveResult result;
        try
        {
            result = await Task.Run(() => ProjectArchiveService.Copy(plan, mode, progress, token), token);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            item.SetStatus(LocalizationService.Format(ResourceKeys.MsgArchiveFailed, "Could not copy: {0}", ex.Message), isError: true);
            return (Outcome.Failed, choice);
        }

        LastTarget = result.TargetDirectory;
        var record = new ArchiveRecord { Destination = result.TargetDirectory, ArchivedUtc = DateTime.UtcNow };
        _host.RecordArchived(item.Folder, record);
        item.LastArchive = record;

        string copied = LocalizationService.Format(ResourceKeys.MsgArchiveCopied, "{0} copied, {1} already there → {2}",
            result.Copied, result.Unchanged, Path.GetFileName(result.TargetDirectory));
        if (result.Failed > 0)
        {
            item.SetStatus(copied + " · " + LocalizationService.Format(ResourceKeys.MsgArchiveFilesFailed, "{0} could not be copied", result.Failed), isError: true);
            return (Outcome.Failed, choice);
        }
        item.SetStatus(copied, isError: false);
        return (Outcome.Archived, choice);
    }

    /// <summary>Shows the conflict question for <paramref name="item"/> and waits for the answer.</summary>
    private async Task<ArchiveConflictChoice> AskConflictAsync(ArchiveProjectItem item, CancellationToken token)
    {
        var tcs = new TaskCompletionSource<ArchiveConflictChoice>(TaskCreationOptions.RunContinuationsAsynchronously);
        _conflict = tcs;
        ConflictProject = item;
        try
        {
            using (token.Register(() => tcs.TrySetCanceled(token)))
            {
                return await tcs.Task;
            }
        }
        finally
        {
            ConflictProject = null;
            _conflict = null;
        }
    }

    [RelayCommand]
    private void UpdateExisting() => _conflict?.TrySetResult(ArchiveConflictChoice.Update);

    [RelayCommand]
    private void MakeNewFolder() => _conflict?.TrySetResult(ArchiveConflictChoice.NewFolder);

    [RelayCommand]
    private void SkipProject() => _conflict?.TrySetResult(ArchiveConflictChoice.Skip);

    /// <summary>Stops the run after the file being copied (files already copied stay in the archive).</summary>
    [RelayCommand]
    public void Cancel() => _cts?.Cancel();
}
