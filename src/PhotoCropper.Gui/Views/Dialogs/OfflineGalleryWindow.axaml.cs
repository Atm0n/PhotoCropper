using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PhotoCropper.Gui.Services;
using PhotoCropper.Gui.ViewModels;

namespace PhotoCropper.Gui.Dialogs;

/// <summary>
/// The offline gallery window (<see cref="OfflineGalleryViewModel"/>), opened from the start screen. It stands apart from
/// projects: it only writes gallery.html into the folder chosen.
/// </summary>
internal sealed partial class OfflineGalleryWindow : Window, IOfflineGalleryHost
{
    public OfflineGalleryWindow()
    {
        InitializeComponent();
        DataContext = new OfflineGalleryViewModel(this);
        KeyDown += OfflineGalleryWindow_KeyDown;
        Opened += (_, _) => btnChooseFolder.Focus();
    }

    private void OfflineGalleryWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void BtnClose_Click(object? sender, RoutedEventArgs e) => Close();

    async Task<string?> IOfflineGalleryHost.PickFolderAsync(string title)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }

    void IOfflineGalleryHost.OpenPath(string path) => _ = UrlLauncher.OpenUrlAsync(this, new Uri(Path.GetFullPath(path)));
}
