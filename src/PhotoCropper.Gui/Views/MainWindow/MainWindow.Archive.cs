using PhotoCropper.Gui.Dialogs;
using PhotoCropper.Gui.Services;

namespace PhotoCropper.Gui;

/// <summary>"Send to archive", opened from the Finish stage (the open project) or the start screen (any projects).</summary>
internal sealed partial class MainWindow
{
    /// <summary>Opens the archive window with <paramref name="projects"/> listed, ticked when <paramref name="select"/>.</summary>
    private async Task ShowArchiveWindowAsync(IEnumerable<string> projects, bool select)
    {
        var window = new ArchiveWindow();
        window.ViewModel.AddProjects(projects, select);
        await window.ShowDialog(this);
    }

    /// <summary>The open project, ready to send.</summary>
    public Task ShowArchiveAsync(string projectFolder) => ShowArchiveWindowAsync([projectFolder], select: true);

    /// <summary>The recent projects, for picking which to send (more can be added from a folder).</summary>
    public Task ShowArchiveForProjectsAsync() =>
        ShowArchiveWindowAsync(SettingsManager.Instance.Settings.RecentProjectFolders, select: false);
}
