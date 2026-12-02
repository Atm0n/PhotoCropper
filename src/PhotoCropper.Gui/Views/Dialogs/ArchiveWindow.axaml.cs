using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PhotoCropper.Gui.Services;
using PhotoCropper.Gui.ViewModels;

namespace PhotoCropper.Gui.Dialogs;

/// <summary>
/// "Send to archive" (see <see cref="ArchiveViewModel"/>): copies projects' finished photos into an archive folder.
/// Its host side keeps the archive folder and each project's last archive in the user settings.
/// </summary>
internal sealed partial class ArchiveWindow : Window, IArchiveHost
{
    public ArchiveWindow()
    {
        InitializeComponent();
        ViewModel = new ArchiveViewModel(this);
        DataContext = ViewModel;
        KeyDown += ArchiveWindow_KeyDown;
        // Closing the window stops a run after the file being copied.
        Closing += (_, _) => ViewModel.Cancel();
    }

    public ArchiveViewModel ViewModel { get; }

    private void ArchiveWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && ViewModel.IsIdle)
        {
            Close();
            e.Handled = true;
        }
    }

    private void BtnClose_Click(object? sender, RoutedEventArgs e) => Close();

    // ---- IArchiveHost ----

    async Task<string?> IArchiveHost.PickFolderAsync(string title)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }

    void IArchiveHost.OpenFolder(string path)
    {
        if (Directory.Exists(path)) _ = UrlLauncher.OpenUrlAsync(this, new Uri(Path.GetFullPath(path)));
    }

    string? IArchiveHost.ArchiveDirectory
    {
        get => SettingsManager.Instance.Settings.ArchiveDirectory;
        set
        {
            SettingsManager.Instance.Settings.ArchiveDirectory = value;
            SettingsManager.Instance.Save();
        }
    }

    ArchiveRecord? IArchiveHost.GetArchiveRecord(string projectFolder) =>
        SettingsManager.Instance.Settings.ArchivedProjects
            .FirstOrDefault(kv => RecentProjects.SameFolder(kv.Key, projectFolder)).Value;

    void IArchiveHost.RecordArchived(string projectFolder, ArchiveRecord record)
    {
        var settings = SettingsManager.Instance.Settings;
        var records = settings.ArchivedProjects
            .Where(kv => !RecentProjects.SameFolder(kv.Key, projectFolder))
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        records[Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder))] = record;
        settings.ArchivedProjects = records;
        SettingsManager.Instance.Save();
    }
}
