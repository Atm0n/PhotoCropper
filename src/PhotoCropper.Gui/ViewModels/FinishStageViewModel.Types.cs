using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Core.Extraction;
using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;

namespace PhotoCropper.Gui.ViewModels;

// The Finish stage: photo types (black and white, sepia, colour), their filter chips and setting them by hand.
internal sealed partial class FinishStageViewModel
{
    // ---- Photo types: shown on each card; the grid can show one type at a time ----

    /// <summary>The chips above the grid: all photos, then each type found, with how many there are.</summary>
    public ObservableCollection<StyleFilterViewModel> StyleFilters { get; } = [];

    private PhotoStyle? _styleFilter;

    /// <summary>The type shown, or null for every photo.</summary>
    public PhotoStyle? StyleFilter => _styleFilter;

    /// <summary>True while some photos haven't been looked at yet.</summary>
    [ObservableProperty]
    public partial bool IsSortingStyles { get; set; }

    /// <summary>Shows only the photos of one type (null: all of them). Photos hidden by it are unmarked.</summary>
    [RelayCommand]
    private void ShowStyle(StyleFilterViewModel? filter)
    {
        _styleFilter = filter?.Style;
        foreach (var row in Photos.Where(p => !Matches(p))) row.IsMarked = false;
        UpdateStyleFilters();
        ShowOnlyFilter();
        UpdateMarks();
    }

    private bool Matches(FinishPhotoViewModel row) => _styleFilter is not { } style || row.Style == style;

    // Types arrive from background loads; in the app they come back on the UI thread, in tests on any thread.
    private readonly Lock _styleLock = new();

    private void ShowOnlyFilter()
    {
        lock (_styleLock)
        {
            var shown = Photos.Where(Matches).ToList();
            if (shown.SequenceEqual(VisiblePhotos)) return;
            VisiblePhotos.Clear();
            foreach (var row in shown) VisiblePhotos.Add(row);
        }
        OnPropertyChanged(nameof(PhotoCounterText));
    }

    private static readonly PhotoStyle[] FilterStyles = [PhotoStyle.BlackAndWhite, PhotoStyle.Sepia, PhotoStyle.FadedColor, PhotoStyle.Color];

    private void UpdateStyleFilters()
    {
        lock (_styleLock)
        {
            RebuildStyleFilters();
        }
    }

    private void RebuildStyleFilters()
    {
        StyleFilters.Clear();
        StyleFilters.Add(new StyleFilterViewModel(null, LocalizationService.GetString(ResourceKeys.LblStyleAll, "All"), Photos.Count, _styleFilter == null));
        foreach (var style in FilterStyles)
        {
            int count = Photos.Count(p => p.Style == style);
            if (count > 0 || _styleFilter == style) StyleFilters.Add(new StyleFilterViewModel(style, StyleName(style), count, _styleFilter == style));
        }
        IsSortingStyles = Photos.Any(p => !p.HasStyle);
    }

    /// <summary>Types found since the last save, to keep in the project once every photo has been looked at.</summary>
    private bool _stylesFound;

    /// <summary>Photos still being looked at.</summary>
    private int _stylesPending;

    private void OnStyleKnown()
    {
        UpdateStyleFilters();
        if (_styleFilter != null) ShowOnlyFilter();
        if (_stylesFound && Volatile.Read(ref _stylesPending) == 0)
        {
            // File names can have the type ({type}): photos exported before it was known may need renaming.
            _stylesFound = false;
            _host.SaveWorkspace();
            RefreshNames();
        }
    }

    /// <summary>
    /// The user set a photo's type (for all marked photos when it is one of them), or asked for it to be found
    /// automatically again (null).
    /// </summary>
    private void OnStyleChosen(FinishPhotoViewModel row, PhotoStyle? style)
    {
        var workspace = _host.Workspace;
        string? workDir = _host.WorkDirectory;
        if (workspace == null || workDir == null) return;

        List<FinishPhotoViewModel> rows = row.IsMarked ? Marked : [row];
        foreach (var target in rows)
        {
            var chosen = style ?? DetectStyle(workDir, target.Photo);
            lock (workspace)
            {
                target.Photo.Style = chosen;
                target.Photo.StyleSetByUser = style != null;
            }
            target.Style = chosen;
        }

        _host.SaveWorkspace();
        UpdateStyleFilters();
        ShowOnlyFilter();
        RefreshNames();
    }

    private static PhotoStyle DetectStyle(string workDir, ProjectPhoto photo) =>
        photo.Cropped?.GetFullPath(workDir) is { } path && File.Exists(path)
            ? StyleCache.GetOrAdd((path, File.GetLastWriteTimeUtc(path)), key => PhotoStyleClassifier.ClassifyFile(key.Path))
            : PhotoPipelineService.DetectStyle(workDir, photo);

    /// <summary>A type's name as shown on cards and chips.</summary>
    public static string StyleName(PhotoStyle style) => style switch
    {
        PhotoStyle.BlackAndWhite => LocalizationService.GetString(ResourceKeys.StyleBlackAndWhite, "Black & white"),
        PhotoStyle.Sepia => LocalizationService.GetString(ResourceKeys.StyleSepia, "Sepia"),
        PhotoStyle.FadedColor => LocalizationService.GetString(ResourceKeys.StyleFadedColor, "Faded colour"),
        PhotoStyle.Color => LocalizationService.GetString(ResourceKeys.StyleColor, "Colour"),
        _ => string.Empty
    };

    // Each file is looked at once per run: a refresh (e.g. after an export) reuses the result while the file is unchanged.
    private static readonly ConcurrentDictionary<(string Path, DateTime WriteTime), PhotoStyle> StyleCache = new();
}

/// <summary>One chip above the Finish grid: a photo type (or all photos) and how many photos it has.</summary>
internal sealed class StyleFilterViewModel(PhotoStyle? style, string name, int count, bool isActive)
{
    public PhotoStyle? Style { get; } = style;
    public int Count { get; } = count;
    public bool IsActive { get; } = isActive;
    public string Text { get; } = $"{name} ({count})";
}
