using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Gui.Services;
using PhotoCropper.OfflineAlbumCreator;
using PhotoCropper.OfflineAlbumCreator.Models;

namespace PhotoCropper.Gui.ViewModels;

/// <summary>What the offline gallery window needs from its view, kept as an interface so it can be tested without UI.</summary>
internal interface IOfflineGalleryHost
{
    /// <summary>Asks for a folder; null when cancelled.</summary>
    Task<string?> PickFolderAsync(string title);

    /// <summary>Opens a file (the gallery, in the browser) or a folder (in the file manager).</summary>
    void OpenPath(string path);
}

/// <summary>
/// The offline gallery window, opened from the start screen: choose a photo folder and a title, and write gallery.html
/// into it (<see cref="GalleryBuilder"/>). It has nothing to do with projects: no project is opened or changed.
/// </summary>
internal sealed partial class OfflineGalleryViewModel(IOfflineGalleryHost host) : ObservableObject
{
    private int _photoCount;

    /// <summary>The user typed a title of their own, so choosing another folder keeps it.</summary>
    private bool _titleEdited;

    /// <summary>The title is being set from the folder's name, not typed.</summary>
    private bool _settingDefaultTitle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolder))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand), nameof(OpenFolderCommand))]
    public partial string Folder { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial string Title { get; set; } = string.Empty;

    /// <summary>How the page looks. A folder that already has a gallery starts with its style, so creating it again keeps its look.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClassicStyle), nameof(IsAlbumStyle))]
    public partial GalleryStyle Style { get; set; }

    /// <summary>The Classic choice is picked (a radio button's two-way binding: picking the other one clears it).</summary>
    public bool IsClassicStyle
    {
        get => Style == GalleryStyle.Classic;
        set { if (value) Style = GalleryStyle.Classic; }
    }

    /// <summary>The Photo album choice is picked.</summary>
    public bool IsAlbumStyle
    {
        get => Style == GalleryStyle.Album;
        set { if (value) Style = GalleryStyle.Album; }
    }

    /// <summary>What the folder holds: "5 albums · 120 photos", or that it has none.</summary>
    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    /// <summary>Photos that will be left out because browsers can't show them, or empty.</summary>
    [ObservableProperty]
    public partial string Warning { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>The gallery written in this window, or null before one is created.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyCanExecuteChangedFor(nameof(OpenGalleryCommand))]
    public partial string? GalleryPath { get; set; }

    [ObservableProperty]
    public partial string ResultMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    public bool HasFolder => Folder.Length > 0;

    public bool HasResult => GalleryPath != null;

    partial void OnTitleChanged(string value)
    {
        if (!_settingDefaultTitle) _titleEdited = !string.IsNullOrWhiteSpace(value);
    }

    [RelayCommand]
    private async Task ChooseFolder()
    {
        string? folder = await host.PickFolderAsync(LocalizationService.GetString(ResourceKeys.LblGalleryFolder, "Photos folder"));
        if (folder != null) await LoadFolderAsync(folder);
    }

    /// <summary>Takes <paramref name="folder"/> as the gallery's folder: its name becomes the title (unless one was typed) and its photos are counted.</summary>
    internal async Task LoadFolderAsync(string folder)
    {
        Folder = folder;
        GalleryPath = null;
        ResultMessage = string.Empty;
        ErrorMessage = string.Empty;
        Summary = string.Empty;
        Warning = string.Empty;
        _photoCount = 0;

        if (GalleryBuilder.ExistingStyle(folder) is { } existing) Style = existing;

        if (!_titleEdited)
        {
            _settingDefaultTitle = true;
            Title = GalleryBuilder.DefaultTitle(folder);
            _settingDefaultTitle = false;
        }

        IsBusy = true;
        try
        {
            var content = await Task.Run(() => GalleryBuilder.Scan(folder));
            _photoCount = content.PhotoCount;
            Summary = _photoCount == 0
                ? LocalizationService.GetString(ResourceKeys.MsgGalleryNoPhotos, "No photos found in this folder (JPEG, PNG, WebP, GIF, AVIF or BMP).")
                : LocalizationService.Format(ResourceKeys.MsgGallerySummary, "{0} albums · {1} photos", content.Albums.Count, _photoCount);
            Warning = content.Unsupported.Count == 0
                ? string.Empty
                : LocalizationService.Format(ResourceKeys.MsgGalleryUnsupported,
                    "{0} files browsers can't show (HEIC, TIFF, RAW) will be left out. Convert them to JPEG to include them.", content.Unsupported.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = LocalizationService.Format(ResourceKeys.MsgGalleryFailed, "Could not create the gallery: {0}", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCreate() => !IsBusy && HasFolder && _photoCount > 0 && !string.IsNullOrWhiteSpace(Title);

    /// <summary>Writes gallery.html into the folder (scanning it again, so photos added meanwhile are in it).</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task Create()
    {
        string folder = Folder;
        string title = Title.Trim();
        GalleryStyle style = Style;
        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            var result = await Task.Run(() => GalleryBuilder.Build(folder, title, style));
            GalleryPath = result.OutputPath;
            ResultMessage = LocalizationService.Format(ResourceKeys.MsgGalleryCreated,
                "Gallery created: {0} albums, {1} photos. Share the whole folder; your family opens {2} in any browser. Create it again after adding or removing photos.",
                result.AlbumCount, result.PhotoCount, Path.GetFileName(result.OutputPath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GalleryPath = null;
            ResultMessage = string.Empty;
            ErrorMessage = LocalizationService.Format(ResourceKeys.MsgGalleryFailed, "Could not create the gallery: {0}", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanOpenGallery() => GalleryPath != null;

    [RelayCommand(CanExecute = nameof(CanOpenGallery))]
    private void OpenGallery()
    {
        if (GalleryPath != null) host.OpenPath(GalleryPath);
    }

    [RelayCommand(CanExecute = nameof(HasFolder))]
    private void OpenFolder()
    {
        if (HasFolder) host.OpenPath(Folder);
    }
}
