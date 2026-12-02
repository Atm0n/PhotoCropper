using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;

namespace PhotoCropper.Gui.ViewModels;

// The Finish stage: exporting finals (and renaming them to the naming pattern), importing photos, the archive.
internal sealed partial class FinishStageViewModel
{
    /// <summary>Exported photos whose file names don't follow the naming pattern (it changed since): Export renames them.</summary>
    private int _misnamed;

    /// <summary>Counts again the photos to rename (after the naming pattern changed).</summary>
    public void RefreshNames()
    {
        CountMisnamed();
        UpdateSummary();
    }

    private void CountMisnamed()
    {
        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        _misnamed = workspace != null && workDir != null
            ? PhotoPipelineService.GetMisnamedFinals(workDir, workspace, _host.GetRenderOptions()).Count
            : 0;
    }

    private void UpdateSummary()
    {
        int stale = Photos.Count(p => p.IsStale);
        IsEmpty = Photos.Count == 0;
        Summary = LocalizationService.Format(ResourceKeys.StageFinishStatus, "{0} photos · {1} to export", Photos.Count, stale);
        if (_misnamed > 0) Summary += " · " + LocalizationService.Format(ResourceKeys.StageFinishToRename, "{0} to rename", _misnamed);
        ExportCommand.NotifyCanExecuteChanged();
    }

    private bool CanExport() => HasProject && (_misnamed > 0 || Photos.Any(p => p.IsStale));

    /// <summary>
    /// Writes the final version of every photo that is new or changed since its last export, and gives exported
    /// photos named under an older pattern the current one.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task Export() => ExportRowsAsync([.. Photos.Where(p => p.IsStale)]);

    private async Task ExportRowsAsync(List<FinishPhotoViewModel> stale)
    {
        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        if (workspace == null || workDir == null || (stale.Count == 0 && _misnamed == 0)) return;

        var options = _host.GetRenderOptions();
        int done = 0, renamed = 0;
        var failures = new List<string>();
        var titles = stale.ToDictionary(row => row.Photo, row => row.Title);

        string busyText = stale.Count > 0
            ? LocalizationService.Format(ResourceKeys.MsgExportingFinal, "Exporting {0} photos...", stale.Count)
            : LocalizationService.Format(ResourceKeys.MsgRenamingFinals, "Renaming {0} photos...", _misnamed);
        await _host.RunBusyAsync(busyText, () => Task.Run(() =>
        {
            // Renamed first, so the photos exported now don't take names the older files are about to get.
            renamed = PhotoPipelineService.RenameFinals(workDir, workspace, options);
            done = PhotoPipelineService.RenderFinals(workDir, workspace, [.. stale.Select(row => row.Photo)], options,
                (photo, ex) => failures.Add($"{titles[photo]}: {ex.Message}"));
        }, CancellationToken.None));

        _host.SaveWorkspace();
        foreach (var row in Photos) row.NotifyRecordChanged();
        CountMisnamed();
        UpdateSummary();

        string message = failures.Count == 0
            ? LocalizationService.Format(ResourceKeys.MsgFinalExported, "Exported {0} photos to Final.", done)
            : LocalizationService.Format(ResourceKeys.MsgExportFailedStatus, "Saved {0} photos; {1} could not be exported.", done, failures.Count);
        if (renamed > 0) message += " " + LocalizationService.Format(ResourceKeys.MsgFinalsRenamed, "Renamed {0} photos to the naming pattern.", renamed);
        _host.ShowStatus(message);
        // Renaming alone is quick: only an export is worth a notification.
        if (stale.Count > 0) _host.NotifyExportCompleted(message, failures.Count == 0);
    }

    /// <summary>Imports photos that were already cropped (e.g. elsewhere) so they can be restored here.</summary>
    [RelayCommand]
    private async Task ImportPhotos()
    {
        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        if (workspace == null || workDir == null) return;

        var paths = await _host.PickPhotosToImportAsync();
        if (paths.Count == 0) return;

        var restoration = _host.DefaultRestoration;
        await _host.RunBusyAsync(
            LocalizationService.Format(ResourceKeys.MsgImportingPhotos, "Importing {0} photos...", paths.Count),
            () => Task.Run(() =>
            {
                foreach (string path in paths)
                {
                    PhotoPipelineService.ImportPhoto(workDir, workspace, path, restoration);
                }
            }, CancellationToken.None));

        _host.SaveWorkspace();
        Refresh();
    }
    /// <summary>
    /// Exports what is not exported yet (the archive gets the Final folder, so it should be complete), then opens
    /// "Send to archive" for this project.
    /// </summary>
    [RelayCommand]
    private async Task SendToArchive()
    {
        if (_host.WorkDirectory is not { } workDir) return;
        var stale = Photos.Where(p => p.IsStale).ToList();
        if (stale.Count > 0 || _misnamed > 0) await ExportRowsAsync(stale);
        await _host.ShowArchiveAsync(workDir);
    }
}
