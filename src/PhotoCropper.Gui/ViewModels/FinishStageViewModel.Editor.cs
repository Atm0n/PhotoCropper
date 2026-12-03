using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;
using System.Collections.ObjectModel;
using Mat = OpenCvSharp.Mat;

namespace PhotoCropper.Gui.ViewModels;

// The Finish stage: the selected photo's editor (before/after preview, repair brush, trim by hand, AI fill).
internal sealed partial class FinishStageViewModel
{
    // ---- Before/after preview of the selected photo ----

    /// <summary>
    /// Longest side of the preview images. Large enough to judge detail when zoomed in the editor (most scanned
    /// photos are smaller, so they are shown at full size), small enough that changes still feel quick.
    /// </summary>
    internal const int PreviewMaxSize = 2048;

    private int _previewVersion;

    [ObservableProperty]
    public partial FinishPhotoViewModel? SelectedPhoto { get; set; }

    /// <summary>The cropped photo, as it is before restoration.</summary>
    [ObservableProperty]
    public partial Bitmap? BeforePreview { get; set; }

    /// <summary>The same photo with its current restoration settings, as Export would write it.</summary>
    [ObservableProperty]
    public partial Bitmap? AfterPreview { get; set; }

    [ObservableProperty]
    public partial bool IsPreviewBusy { get; set; }

    public bool HasSelection => SelectedPhoto != null;

    partial void OnSelectedPhotoChanged(FinishPhotoViewModel? value)
    {
        IsTrimMode = false;
        TrimPreview = null;
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(PhotoCounterText));
        CopySettingsToAllCommand.NotifyCanExecuteChanged();
        _ = UpdatePreviewAsync();
    }

    /// <summary>
    /// After a pause, the preview is rendered again from the full-size photo when dust removal is on: dust
    /// detection depends on pixel size, so only a full-size pass shows exactly what Export will write.
    /// </summary>
    internal TimeSpan FullQualityDelay { get; set; } = TimeSpan.FromMilliseconds(600);

    [RelayCommand]
    private void ClosePreview() => SelectedPhoto = null;

    /// <summary>Opens the next photo in the editor (wraps around).</summary>
    [RelayCommand]
    private void NextPhoto() => StepPhoto(+1);

    /// <summary>Opens the previous photo in the editor (wraps around).</summary>
    [RelayCommand]
    private void PreviousPhoto() => StepPhoto(-1);

    private void StepPhoto(int step)
    {
        if (SelectedPhoto == null) return;
        var list = StepList(SelectedPhoto);
        if (list.Count == 0) return;
        int index = list.IndexOf(SelectedPhoto);
        SelectedPhoto = list[((index + step) % list.Count + list.Count) % list.Count];
    }

    /// <summary>
    /// The photos the arrows step through: those shown, so a filtered grid's filmstrip and arrows stay within that
    /// type (or every photo, if the open one isn't shown).
    /// </summary>
    private ObservableCollection<FinishPhotoViewModel> StepList(FinishPhotoViewModel row) =>
        VisiblePhotos.Contains(row) ? VisiblePhotos : Photos;

    /// <summary>"PHOTO 3 OF 42" for the open photo, counted in the photos the arrows step through.</summary>
    public string PhotoCounterText
    {
        get
        {
            if (SelectedPhoto is not { } row) return string.Empty;
            var list = StepList(row);
            int index = list.IndexOf(row);
            return index < 0
                ? string.Empty
                : LocalizationService.Format(ResourceKeys.PhotoCounter, "PHOTO {0} OF {1}", index + 1, list.Count);
        }
    }

    /// <summary>Refreshes the texts built in code (after a language change).</summary>
    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(PhotoCounterText));
        OnPropertyChanged(nameof(MarkedText));
        UpdateSummary();
    }

    // ---- Repair brush (painting happens in the view; finished strokes arrive here) ----

    /// <summary>Brush mode: the preview shows one large "After" image to paint repairs on.</summary>
    [ObservableProperty]
    public partial bool IsRepairMode { get; set; }

    /// <summary>Brush size from 1 to 50; the brush radius is this many thousandths of the photo's width.</summary>
    [ObservableProperty]
    public partial double BrushSize { get; set; } = 8;

    /// <summary>The selected photo has strokes from an earlier crop of a different size; they are not applied.</summary>
    [ObservableProperty]
    public partial bool RepairsOutdated { get; set; }

    /// <summary>Full size of the selected cropped photo, known once its preview has been rendered.</summary>
    private System.Drawing.Size _previewSourceSize;

    internal float BrushRadius => (float)(Math.Clamp(BrushSize, 1, 50) / 1000.0);

    /// <summary>
    /// Adds a stroke painted on the preview. <paramref name="normalizedPoints"/> are fractions of the photo's width
    /// and height (0..1), as the view measures them on the displayed image.
    /// </summary>
    public void AddRepairStroke(IReadOnlyList<(double X, double Y)> normalizedPoints)
    {
        ArgumentNullException.ThrowIfNull(normalizedPoints);
        var row = SelectedPhoto;
        if (row == null || normalizedPoints.Count == 0 || _previewSourceSize.IsEmpty) return;

        var stroke = new RepairStroke
        {
            Radius = BrushRadius,
            Method = UseAiFill && IsAiModelInstalled ? RepairMethod.Ai : RepairMethod.Quick,
        };
        foreach (var (x, y) in normalizedPoints)
        {
            stroke.Points.Add((float)Math.Clamp(x, 0, 1));
            stroke.Points.Add((float)Math.Clamp(y, 0, 1));
        }
        row.AddRepair(stroke, _previewSourceSize.Width, _previewSourceSize.Height);
    }

    [RelayCommand]
    private void ToggleRepairMode() => IsRepairMode = !IsRepairMode;

    // ---- Trim adjusted by hand (the edges are dragged in the view; the result arrives here) ----

    /// <summary>The part of the shown photo that the final photo keeps, as fractions of its size; null when nothing is trimmed.</summary>
    [ObservableProperty]
    public partial System.Drawing.RectangleF? TrimPreview { get; set; }

    /// <summary>Adjust mode: the trim's edges can be dragged on the photo.</summary>
    [ObservableProperty]
    public partial bool IsTrimMode { get; set; }

    /// <summary>The whole photo: where adjusting starts when no border was found.</summary>
    private static readonly System.Drawing.RectangleF WholePhoto = new(0, 0, 1, 1);

    partial void OnIsTrimModeChanged(bool value)
    {
        if (!value)
        {
            if (SelectedPhoto is not { TrimWhiteBorders: true }) TrimPreview = null;
            return;
        }
        IsRepairMode = false;
        if (SelectedPhoto is { TrimWhiteBorders: false } row) row.TrimWhiteBorders = true;
        TrimPreview ??= WholePhoto;
    }

    partial void OnIsRepairModeChanged(bool value)
    {
        if (value) IsTrimMode = false;
    }

    [RelayCommand]
    private void ToggleTrimMode() => IsTrimMode = !IsTrimMode;

    /// <summary>Keeps <paramref name="area"/> (fractions of the photo's width and height) of the open photo, set by hand.</summary>
    internal void SetManualTrim(System.Drawing.RectangleF area)
    {
        if (SelectedPhoto is not { } row) return;
        TrimPreview = area; // at once, so the frame doesn't jump back until the preview is rendered again
        row.ManualTrim = new TrimArea { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
    }

    /// <summary>Goes back to finding the border automatically.</summary>
    [RelayCommand]
    private void ResetTrim()
    {
        if (SelectedPhoto is { } row) row.ManualTrim = null;
    }

    // ---- AI fill (LaMa): optional model, downloaded once on request ----

    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromMinutes(30) };
    private CancellationTokenSource? _downloadCts;

    /// <summary>New strokes are filled by AI instead of the quick fill.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAiDownload))]
    public partial bool UseAiFill { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAiDownload))]
    public partial bool IsAiModelInstalled { get; set; } = Core.Extraction.AiInpainting.IsAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAiDownload))]
    [NotifyCanExecuteChangedFor(nameof(DownloadAiModelCommand))]
    public partial bool IsAiModelDownloading { get; set; }

    /// <summary>Download progress, 0 to 100.</summary>
    [ObservableProperty]
    public partial double AiDownloadProgress { get; set; }

    /// <summary>Why the last download failed, or null.</summary>
    [ObservableProperty]
    public partial string? AiDownloadError { get; set; }

    /// <summary>The model is being loaded into memory (takes several seconds, once per session).</summary>
    [ObservableProperty]
    public partial bool IsAiModelLoading { get; set; }

    /// <summary>AI fill is chosen but the model isn't downloaded yet: offer the download.</summary>
    public bool ShowAiDownload => UseAiFill && !IsAiModelInstalled;

    /// <summary>Downloads and verifies the model (tests replace this).</summary>
    internal Func<IProgress<double>, CancellationToken, Task> DownloadModel { get; set; } =
        (progress, token) => Core.Extraction.AiModelStore.DownloadLamaAsync(SharedHttpClient, progress, token);

    /// <summary>Whether the model is downloaded (tests replace this).</summary>
    internal Func<bool> CheckAiModelInstalled { get; set; } = () => Core.Extraction.AiInpainting.IsAvailable;

    /// <summary>Loads the model in the background (tests replace this).</summary>
    internal Func<Task> PreloadModel { get; set; } = Core.Extraction.AiInpainting.PreloadAsync;

    partial void OnUseAiFillChanged(bool value)
    {
        if (value && IsAiModelInstalled) _ = PreloadAsync();
    }

    private async Task PreloadAsync()
    {
        if (Core.Extraction.AiInpainting.IsLoaded) return;
        IsAiModelLoading = true;
        try
        {
            await PreloadModel();
        }
        finally
        {
            IsAiModelLoading = false;
        }
    }

    private bool CanDownloadAiModel() => !IsAiModelDownloading;

    [RelayCommand(CanExecute = nameof(CanDownloadAiModel))]
    private async Task DownloadAiModelAsync()
    {
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        IsAiModelDownloading = true;
        AiDownloadError = null;
        AiDownloadProgress = 0;
        try
        {
            // Progress<T> reports on the UI thread it was created on.
            await DownloadModel(new Progress<double>(p => AiDownloadProgress = p * 100), _downloadCts.Token);
            IsAiModelInstalled = CheckAiModelInstalled();
            if (IsAiModelInstalled && UseAiFill) _ = PreloadAsync();
        }
        catch (OperationCanceledException)
        {
            AiDownloadProgress = 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            AiDownloadError = ex.Message;
        }
        finally
        {
            IsAiModelDownloading = false;
        }
    }

    [RelayCommand]
    private void CancelAiDownload() => _downloadCts?.Cancel();

    /// <summary>
    /// Renders the selected photo before and after its repairs and restoration (at preview size). Only the latest
    /// request is shown: a request superseded by a newer selection or change is discarded.
    /// </summary>
    internal async Task UpdatePreviewAsync()
    {
        int version = ++_previewVersion;
        var row = SelectedPhoto;
        string? workDir = _host.WorkDirectory;

        if (row?.Photo.Cropped == null || workDir == null)
        {
            SetPreview(null, null);
            TrimPreview = null;
            IsPreviewBusy = false;
            RepairsOutdated = false;
            return;
        }

        // Snapshot the inputs: the user may keep painting or changing settings while this renders.
        var request = new PreviewRequest(
            row.Photo.Cropped.GetFullPath(workDir),
            row.Photo.Restoration,
            [.. row.Photo.Repairs],
            new System.Drawing.Size(row.Photo.RepairImageWidth, row.Photo.RepairImageHeight));
        IsPreviewBusy = true;

        var result = await TryRenderAsync(request, fullQuality: false);
        if (version != _previewVersion)
        {
            result?.Dispose(); // a newer request is on its way
            return;
        }

        if (result != null)
        {
            _previewSourceSize = result.SourceSize;
            RepairsOutdated = row.Photo.AreRepairsOutdated(result.SourceSize.Width, result.SourceSize.Height);
        }
        SetPreview(result?.Before, result?.After);
        if (result != null) TrimPreview = result.Trim ?? (IsTrimMode ? WholePhoto : null);
        IsPreviewBusy = false;

        // Dust removal and repairs fill in pixels, which looks slightly different at preview size than in the
        // export; after a pause, render them from the full photo so the preview matches exactly.
        bool needsExactPass = request.Restoration.RemoveDust || (request.Repairs.Count > 0 && !RepairsOutdated);
        if (result == null || !needsExactPass) return;
        if (FullQualityDelay > TimeSpan.Zero)
        {
            await Task.Delay(FullQualityDelay, CancellationToken.None);
            if (version != _previewVersion) return;
        }

        var exact = await TryRenderAsync(request, fullQuality: true);
        if (version != _previewVersion || exact == null)
        {
            exact?.Dispose();
            return;
        }
        SetPreview(exact.Before, exact.After);
        TrimPreview = exact.Trim ?? (IsTrimMode ? WholePhoto : null);
    }

    private sealed record PreviewRequest(string Path, RestorationSettings Restoration, List<RepairStroke> Repairs, System.Drawing.Size RepairImageSize);

    /// <summary>A rendered preview. Owns its bitmaps.</summary>
    private sealed class PreviewResult : IDisposable
    {
        /// <param name="trim">The part the final photo keeps, as fractions of the photo's size; null when nothing is trimmed.</param>
        public PreviewResult(Bitmap before, Bitmap? after, System.Drawing.Size sourceSize, System.Drawing.RectangleF? trim = null)
        {
            Before = before;
            After = after;
            SourceSize = sourceSize;
            Trim = trim;
        }

        public Bitmap Before { get; }
        public Bitmap? After { get; }
        public System.Drawing.Size SourceSize { get; }
        public System.Drawing.RectangleF? Trim { get; }

        public void Dispose()
        {
            if (After != null && !ReferenceEquals(After, Before)) After.Dispose();
            Before.Dispose();
        }
    }

    private static async Task<PreviewResult?> TryRenderAsync(PreviewRequest request, bool fullQuality)
    {
        try
        {
            return await Task.Run(() => RenderPreview(request, fullQuality));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            System.Diagnostics.Trace.TraceWarning($"[PhotoCropper] Could not render preview for '{request.Path}': {ex.Message}");
            return null;
        }
    }

    /// <param name="fullQuality">
    /// Repair and restore the full-size photo and shrink the result (exactly what Export writes), instead of working
    /// on a shrunken copy (fast, but filled-in areas can differ slightly).
    /// </param>
    private static PreviewResult RenderPreview(PreviewRequest request, bool fullQuality)
    {
        using Mat full = Core.Export.RestoreStage.ReadImage(request.Path);
        using Mat small = Shrink(full);
        var sourceSize = new System.Drawing.Size(full.Width, full.Height);

        // Strokes from an earlier crop of a different size would land in the wrong place: skip them.
        List<RepairStroke> repairs = request.Repairs.Count > 0 && request.RepairImageSize == sourceSize
            ? request.Repairs
            : [];

        if (!request.Restoration.ChangesPhoto && repairs.Count == 0) return new PreviewResult(MatBitmapConverter.ToAvaloniaBitmap(small), null, sourceSize);

        Bitmap? after = RenderAfter(fullQuality ? full : small, request.Restoration, repairs, shrink: fullQuality, out var trim);
        try
        {
            var result = new PreviewResult(MatBitmapConverter.ToAvaloniaBitmap(small), after, sourceSize, trim);
            after = null; // The result owns it now.
            return result;
        }
        finally
        {
            after?.Dispose();
        }
    }

    /// <summary>
    /// The restored photo for the preview. The whole photo is shown, so it lines up with the original and repair
    /// strokes land where they are painted; the viewer shades what the trim leaves out.
    /// </summary>
    /// <param name="shrink">Shrink the result to the preview's size (it was rendered from the full-size photo).</param>
    /// <param name="trim">The part the final photo keeps, as fractions of the photo's size; null when nothing is trimmed.</param>
    private static Bitmap RenderAfter(Mat source, RestorationSettings restoration, List<RepairStroke> repairs, bool shrink, out System.Drawing.RectangleF? trim)
    {
        using Mat rendered = Core.Export.RestoreStage.RenderKeepingBorder(source, restoration, repairs, out var picture);
        trim = picture is { } keep
            ? new System.Drawing.RectangleF((float)keep.X / rendered.Width, (float)keep.Y / rendered.Height,
                (float)keep.Width / rendered.Width, (float)keep.Height / rendered.Height)
            : null;
        if (!shrink) return MatBitmapConverter.ToAvaloniaBitmap(rendered);

        using Mat shrunk = Shrink(rendered);
        return MatBitmapConverter.ToAvaloniaBitmap(shrunk);
    }

    /// <summary>A copy no larger than <see cref="PreviewMaxSize"/> on its longest side.</summary>
    private static Mat Shrink(Mat image)
    {
        Mat result = new();
        double scale = Math.Min(1.0, (double)PreviewMaxSize / Math.Max(image.Width, image.Height));
        if (scale < 1.0)
        {
            OpenCvSharp.Cv2.Resize(image, result, new OpenCvSharp.Size(
                Math.Max(1, (int)Math.Round(image.Width * scale)),
                Math.Max(1, (int)Math.Round(image.Height * scale))), 0, 0, OpenCvSharp.InterpolationFlags.Area);
        }
        else
        {
            image.CopyTo(result);
        }
        return result;
    }
    /// <summary>Shows new preview images; with no restoration, After shows the same image as Before.</summary>
    private void SetPreview(Bitmap? before, Bitmap? after)
    {
        var oldBefore = BeforePreview;
        var oldAfter = AfterPreview;
        BeforePreview = before;
        AfterPreview = after ?? before;
        if (oldAfter != null && !ReferenceEquals(oldAfter, oldBefore)) oldAfter.Dispose();
        oldBefore?.Dispose();
    }
}
