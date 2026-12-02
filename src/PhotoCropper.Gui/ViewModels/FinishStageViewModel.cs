using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Core.Extraction;
using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;
using System.Collections.ObjectModel;

namespace PhotoCropper.Gui.ViewModels;

/// <summary>Stage 3: restore cropped photos (each with its own settings) and export them to Final/.</summary>
internal sealed partial class FinishStageViewModel : ObservableObject, IDisposable
{
    /// <summary>Thumbnail width in pixels; decoding at this size keeps memory low for large photos.</summary>
    internal const int ThumbnailWidth = 240;

    private readonly IStageHost _host;

    public FinishStageViewModel(IStageHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    public ObservableCollection<FinishPhotoViewModel> Photos { get; } = [];

    /// <summary>The photos shown in the grid and the filmstrip: all of them, or those of the chosen type.</summary>
    public ObservableCollection<FinishPhotoViewModel> VisiblePhotos { get; } = [];

    [ObservableProperty]
    public partial bool HasProject { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    public void Refresh()
    {
        string? selectedId = SelectedPhoto?.Title;
        foreach (var old in Photos) old.Thumbnail?.Dispose();
        Photos.Clear();
        _thumbnailLoads.Clear();
        Volatile.Write(ref _stylesPending, 0);

        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        HasProject = workspace != null && workDir != null;
        if (workspace != null && workDir != null)
        {
            List<ProjectPhoto> photos;
            lock (workspace)
            {
                photos = [.. workspace.Photos.Where(p => p.Cropped != null)
                    .OrderBy(p => p.ScanRelativePath == null)
                    .ThenBy(p => p.ScanRelativePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(p => p.Number)];
            }

            foreach (var photo in photos)
            {
                // A type found before (or set by hand) is kept in the project: only new photos are looked at.
                var row = new FinishPhotoViewModel(photo, OnPhotoChanged) { Style = photo.Style };
                row.MarkChanged += _ => UpdateMarks();
                row.StyleChosen += OnStyleChosen;
                Photos.Add(row);
                bool needsStyle = !row.HasStyle;
                if (needsStyle) Interlocked.Increment(ref _stylesPending);
                _thumbnailLoads.Add(LoadThumbnailAsync(row, photo.Cropped!.GetFullPath(workDir), needsStyle));
            }
        }

        CountMisnamed();
        UpdateStyleFilters();
        ShowOnlyFilter();

        // Keep the previewed photo selected across refreshes (e.g. after importing).
        SelectedPhoto = selectedId == null ? null : Photos.FirstOrDefault(p => p.Title == selectedId);
        _markAnchor = null;
        UpdateMarks();
        UpdateSummary();
    }

    // ---- Several photos at once: marked in the grid, then one click applies to all of them ----

    private FinishPhotoViewModel? _markAnchor;

    /// <summary>How many photos are marked.</summary>
    [ObservableProperty]
    public partial int MarkedCount { get; set; }

    public bool HasMarks => MarkedCount > 0;

    /// <summary>"3 selected", for the bulk actions bar.</summary>
    public string MarkedText => LocalizationService.Format(ResourceKeys.LblMarkedCount, "{0} selected", MarkedCount);

    partial void OnMarkedCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasMarks));
        OnPropertyChanged(nameof(MarkedText));
    }

    private List<FinishPhotoViewModel> Marked => [.. Photos.Where(p => p.IsMarked)];

    private void UpdateMarks()
    {
        MarkedCount = Photos.Count(p => p.IsMarked);
        RaiseMarkedToggles();
    }

    /// <summary>
    /// Ctrl+click marks or unmarks one photo; Shift+click marks every photo from the last one clicked to this one.
    /// </summary>
    public void ToggleMark(FinishPhotoViewModel row, bool range)
    {
        ArgumentNullException.ThrowIfNull(row);
        int to = VisiblePhotos.IndexOf(row);
        if (to < 0) return;
        int from = range && _markAnchor != null ? VisiblePhotos.IndexOf(_markAnchor) : -1;
        if (from >= 0)
        {
            for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) VisiblePhotos[i].IsMarked = true;
        }
        else
        {
            row.IsMarked = !row.IsMarked;
        }
        _markAnchor = row;
    }

    /// <summary>Marks every photo shown (all of them, or those of the chosen type).</summary>
    [RelayCommand]
    private void MarkAll()
    {
        foreach (var row in VisiblePhotos) row.IsMarked = true;
    }

    // ---- Rotating (for photos whose orientation the Crops stage missed) ----

    [RelayCommand]
    private Task RotateClockwise() => SelectedPhoto is { } row ? RotateRowsAsync([row], clockwise: true) : Task.CompletedTask;

    [RelayCommand]
    private Task RotateCounterClockwise() => SelectedPhoto is { } row ? RotateRowsAsync([row], clockwise: false) : Task.CompletedTask;

    /// <summary>Turns every marked photo a quarter turn clockwise.</summary>
    [RelayCommand]
    private Task RotateMarked() => RotateRowsAsync(Marked, clockwise: true);

    /// <summary>
    /// Turns photos a quarter turn: their cropped files, their boxes on the scans (so the Crops stage agrees), and
    /// their repair strokes and hand-set trim. Their final photos become out of date.
    /// </summary>
    internal async Task RotateRowsAsync(IReadOnlyList<FinishPhotoViewModel> rows, bool clockwise)
    {
        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        if (workspace == null || workDir == null || rows.Count == 0) return;

        var rotated = new List<FinishPhotoViewModel>();
        await Task.Run(() =>
        {
            foreach (var row in rows)
            {
                try
                {
                    PhotoPipelineService.RotatePhoto(workDir, workspace, row.Photo, clockwise);
                    rotated.Add(row);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not rotate '{row.Title}': {ex.Message}");
                }
            }
        }, CancellationToken.None);

        foreach (string scan in rotated.Select(r => r.Photo.ScanRelativePath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            _host.ScanCropsChanged(scan);
        }
        _host.SaveWorkspace();

        foreach (var row in rotated)
        {
            row.NotifyRecordChanged();
            var old = row.Thumbnail;
            // Turning keeps the colours, so the type stays.
            await LoadThumbnailAsync(row, row.Photo.Cropped!.GetFullPath(workDir), needsStyle: false);
            if (!ReferenceEquals(old, row.Thumbnail)) old?.Dispose();
        }
        UpdateSummary();
        _host.ShowStatus(rotated.Count == 1
            ? LocalizationService.GetString(ResourceKeys.MsgPhotoRotated, "Photo rotated.")
            : LocalizationService.Format(ResourceKeys.MsgBatchRotated, "{0} photos rotated.", rotated.Count));

        if (SelectedPhoto is { } open && rotated.Contains(open))
        {
            TrimPreview = null;
            await UpdatePreviewAsync();
        }
    }

    /// <summary>Gives each marked photo the preset that suits its kind of print (black and white, sepia, faded, colour).</summary>
    [RelayCommand]
    private void ApplySuggestedToMarked()
    {
        foreach (var row in Marked) row.ApplySuggestedPreset();
    }

    private readonly List<Task> _thumbnailLoads = [];

    /// <summary>Completes when the thumbnails and types of the current photos are loaded (for tests).</summary>
    internal Task WhenThumbnailsLoaded() => Task.WhenAll([.. _thumbnailLoads]);

    [RelayCommand]
    private void ClearMarks()
    {
        foreach (var row in Photos) row.IsMarked = false;
        _markAnchor = null;
    }

    /// <summary>Applies a preset to every marked photo.</summary>
    [RelayCommand]
    private void ApplyPresetToMarked(string? name)
    {
        foreach (var row in Marked) row.ApplyPreset(name);
    }

    // The bulk bar's checkboxes: ticked when every marked photo has the option, empty when none has it, and a dash
    // when some have it. A click turns it on for all of them, or off when all of them already had it.
    // A click on a dash always turns it on, whatever the checkbox sends (it may send false or null).

    /// <summary>Automatic restoration for the marked photos.</summary>
    public bool? MarkedRestoreColors
    {
        get => MarkedState(p => p.RestoreColors);
        set => SetForMarked(MarkedRestoreColors == null || value != false, (p, on) => p.RestoreColors = on);
    }

    /// <summary>Dust and scratch removal for the marked photos.</summary>
    public bool? MarkedRemoveDust
    {
        get => MarkedState(p => p.RemoveDust);
        set => SetForMarked(MarkedRemoveDust == null || value != false, (p, on) => p.RemoveDust = on);
    }

    /// <summary>White-border trimming for the marked photos.</summary>
    public bool? MarkedTrimWhiteBorders
    {
        get => MarkedState(p => p.TrimWhiteBorders);
        set => SetForMarked(MarkedTrimWhiteBorders == null || value != false, (p, on) => p.TrimWhiteBorders = on);
    }

    private bool? MarkedState(Func<FinishPhotoViewModel, bool> option)
    {
        var marked = Marked;
        if (marked.Count == 0) return false;
        int on = marked.Count(option);
        return on == marked.Count ? true : on == 0 ? false : null;
    }

    private void SetForMarked(bool on, Action<FinishPhotoViewModel, bool> set)
    {
        foreach (var row in Marked) set(row, on);
        RaiseMarkedToggles();
    }

    private void RaiseMarkedToggles()
    {
        OnPropertyChanged(nameof(MarkedRestoreColors));
        OnPropertyChanged(nameof(MarkedRemoveDust));
        OnPropertyChanged(nameof(MarkedTrimWhiteBorders));
    }

    /// <summary>Copies the open photo's settings to every marked photo.</summary>
    [RelayCommand]
    private void CopySettingsToMarked()
    {
        var settings = SelectedPhoto?.Photo.Restoration;
        if (settings == null) return;
        foreach (var row in Marked) row.ApplySettings(settings);
    }

    /// <summary>Exports the marked photos that are new or changed since their last export.</summary>
    [RelayCommand]
    private Task ExportMarked() => ExportRowsAsync([.. Marked.Where(p => p.IsStale)]);

    private async Task LoadThumbnailAsync(FinishPhotoViewModel row, string path, bool needsStyle)
    {
        try
        {
            var bitmap = await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return Bitmap.DecodeToWidth(stream, ThumbnailWidth);
            }, CancellationToken.None);
            row.Thumbnail = bitmap;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not load thumbnail '{path}': {ex.Message}");
        }

        if (!needsStyle) return;
        try
        {
            var style = await Task.Run(() =>
                StyleCache.GetOrAdd((path, File.GetLastWriteTimeUtc(path)), key => PhotoStyleClassifier.ClassifyFile(key.Path)),
                CancellationToken.None);
            if (_host.Workspace is { } workspace && style != PhotoStyle.Unknown)
            {
                lock (workspace)
                {
                    if (row.Photo.Style == PhotoStyle.Unknown) row.Photo.Style = style;
                }
                _stylesFound = true;
            }
            if (!row.HasStyle) row.Style = style;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCvSharp.OpenCVException)
        {
            System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not tell the type of '{path}': {ex.Message}");
        }
        // A load left over from before a refresh no longer counts.
        if (!Photos.Contains(row)) return;
        Interlocked.Decrement(ref _stylesPending);
        OnStyleKnown();
    }

    /// <summary>
    /// How long after the last setting change the workspace is saved and the preview re-rendered, so dragging a
    /// slider doesn't write session.json and re-render on every step. Zero commits immediately (used by tests).
    /// </summary>
    internal TimeSpan ChangeDebounce { get; set; } = TimeSpan.FromMilliseconds(250);

    private CancellationTokenSource? _changeCts;

    private void OnPhotoChanged(FinishPhotoViewModel row)
    {
        UpdateSummary();
        if (row.IsMarked) RaiseMarkedToggles();
        if (ReferenceEquals(row, SelectedPhoto) && !row.TrimWhiteBorders) IsTrimMode = false;
        CopySettingsToAllCommand.NotifyCanExecuteChanged();

        _changeCts?.Cancel();
        _changeCts?.Dispose();
        _changeCts = null;

        if (ChangeDebounce <= TimeSpan.Zero)
        {
            CommitChanges();
            return;
        }

        _changeCts = new CancellationTokenSource();
        _ = CommitAfterDelayAsync(_changeCts.Token);
    }

    private async Task CommitAfterDelayAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(ChangeDebounce, token);
        }
        catch (OperationCanceledException)
        {
            return; // superseded by a newer change
        }
        CommitChanges();
    }

    /// <summary>Saves per-photo choices (as they are made, not only on export) and refreshes the preview.</summary>
    private void CommitChanges()
    {
        _host.SaveWorkspace();
        if (SelectedPhoto != null) _ = UpdatePreviewAsync();
    }

    public void Dispose()
    {
        _changeCts?.Cancel();
        _changeCts?.Dispose();
        _changeCts = null;
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        _previewVersion++; // drop any preview still rendering
        SetPreview(null, null);
        foreach (var row in Photos) row.Thumbnail?.Dispose();
    }

    /// <summary>Copies the selected photo's restoration settings (e.g. a tweaked preset) to every photo.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void CopySettingsToAll()
    {
        var settings = SelectedPhoto?.Photo.Restoration;
        if (settings == null) return;
        foreach (var row in Photos)
        {
            row.ApplySettings(settings);
        }
    }

    [RelayCommand]
    private void OpenFinalFolder()
    {
        if (_host.WorkDirectory != null)
        {
            _host.OpenFolder(ProjectWorkspaceService.GetFinalDirectory(_host.WorkDirectory));
        }
    }
}
