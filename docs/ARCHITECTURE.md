# Architecture

How PhotoCropper works inside: the projects of the solution, the project folder on disk, the detection pipeline,
orientation, restoration and export, and the structure of the app. For building and testing, see
[Development](DEVELOPMENT.md).

PhotoCropper is a .NET 11 solution. Image work is done with OpenCV through
[OpenCvSharp](https://github.com/shimat/opencvsharp); the app uses [Avalonia UI](https://avaloniaui.net/), and
neural networks (face detection, AI fill) run locally, with OpenCV and ONNX Runtime. Photos never leave the
computer: the only network use is the update check (which can be turned off), the one-time AI model download, and
network scanners.

## Projects

```mermaid
flowchart TD
    subgraph Apps
        GUI["PhotoCropper.Gui<br/>Avalonia, MVVM"]
        CLI["PhotoCropper.Cli<br/>Spectre.Console"]
    end

    subgraph Libraries
        Core["PhotoCropper.Core<br/>engine, projects, scanning"]
        Gallery["PhotoCropper.OfflineAlbumCreator<br/>gallery.html"]
    end

    subgraph Native["Native and models"]
        OpenCV["OpenCV 5<br/>via OpenCvSharp"]
        NAPS2["NAPS2.Sdk<br/>TWAIN, WIA, SANE, eSCL"]
        YuNet["YuNet face model<br/>embedded"]
        LaMa["LaMa via ONNX Runtime<br/>optional download"]
    end

    GUI --> Core
    GUI --> Gallery
    CLI --> Core
    CLI --> Gallery
    Core --> OpenCV
    Core --> NAPS2
    Core --> YuNet
    Core --> LaMa
```

`PhotoCropper.Core` holds everything that isn't UI, by folder:

| Folder | What it does | Main types |
|---|---|---|
| `Detection/` | Finds the photos on a scan | `PhotoDetector`, `BackgroundAnalyzer`, `ForegroundMaskGenerator`, `CandidateExtractor`, `CandidateResolutionFilter`, `PageSplitter`, `AutoTuneService`, `PhotoAtPointLocator` |
| `Extraction/` | Cuts photos out, straightens, turns upright, restores, repairs | `PhotoExtractionEngine`, `EdgeRefinementService`, `AutoOrientationService`, `FaceOrientationService`, `PhotoStyleClassifier`, `PhotoRestorationService`, `PhotoRepairService`, `AiInpainting`, `AiModelStore` |
| `Export/` | Writes final photos: format, names, metadata | `RestoreStage`, `PhotoExporter`, `FileNameTemplateHelper`, `ExifMetadataWriter`, `ExportPathResolver` |
| `Workspace/` | Project folders and their pipeline, `session.json`, archiving | `ProjectWorkspaceService`, `PhotoPipelineService`, `ProjectArchiveService`, `ProjectLock` |
| `Scanning/` | Flatbed scanners | `IScannerService`, `Naps2ScannerService` |
| `Updates/` | Asks GitHub for the latest release | `UpdateCheckService` |
| `Common/`, `IO/`, `Models/` | Image I/O and OpenCV helpers, file discovery, options and records | `ImageIo`, `ImageFileCollector`, `DetectionOptions`, `CropCandidate` |

`PhotoCropperEngine` is the facade for one scan: it holds the scan and its photos, and runs detection, auto-tune,
box edits (move, rotate, delete, draw, Find Photo) and re-extraction.

## A project on disk

A project is a folder with one sub-folder per stage. Each stage reads the folder before it and writes its own, so
earlier files are never changed and any stage can be redone, or started from imported files.

```text
Family album/
├── RawScans/       scan_0001.png ...         the scans, exactly as acquired
├── Cropped/        scan_0001_p01.png ...     one lossless PNG per photo: straightened, upright, no colour changes
├── Final/          Family album_1 BW_0001_001.jpg ...   restored, with metadata, named by the export pattern
└── session.json    every scan's boxes, every photo's settings, and what each file was made from
```

- **Scans are on disk at once.** A scanned or imported page is written to `RawScans/` before anything else
  happens, so nothing is held only in memory.
- **Photos have permanent IDs.** Cropping a scan again matches the new boxes to the old photos (by overlap), so
  each photo keeps its settings, repairs and metadata, and its files are replaced instead of duplicated.
- **Files are tracked.** `session.json` records each file the pipeline wrote, with its size and time, relative to
  the project folder (so a project can be moved or synced). A final photo is known to be out of date when its
  cropped photo or settings change, so only those are exported again, and a file the user edited is never
  overwritten.
- **Autosave.** Every edit is written to `session.json` a moment after it is made, and before the app closes or
  switches project. If `session.json` is lost, it is rebuilt from `RawScans/`.
- **One owner at a time.** `ProjectLock` keeps a lock file open in the project, so the app and the CLI can't both
  work on it and save over each other. The operating system releases it if the process dies.
- **Older layouts are upgraded.** Projects from before 2.0 exported into `Cropped/`; those files move to `Final/`
  the first time the project is opened.

`PhotoPipelineService` runs the stages (`RawScans → Cropped → Final`) for both the app and the CLI's `--project`.
`ProjectArchiveService` copies a project's `Final/` into an archive folder, only reading the project.

## Detecting photos

Detection runs on a copy of the scan scaled to at most 1600 px, and the boxes found are mapped back to the full
scan for cropping.

```mermaid
flowchart TD
    Scan["Scan (full resolution)"] --> Prepare
    Prepare["Prepare: pad with the background colour,<br/>paint over the scanner's bezel"] --> Bg
    Bg["Background: sample 8 spots (corners, side middles),<br/>take the median HSV colour"] --> Passes
    Passes["Foreground masks at 6 tolerances around the chosen one<br/>(HSV distance + Canny edges, run in parallel)"] --> Shapes
    Shapes["Shapes: contours, rotated rectangles,<br/>scored by convexity and rectangularity"] --> Resolve
    Resolve["Resolve: split composites of two photos,<br/>drop overlaps and duplicates"] --> Page
    Page{"One big box on a<br/>light album page?"} -->|yes| Split["PageSplitter: search again<br/>against the page's paper"]
    Page -->|no| Boxes["Boxes"]
    Split --> Boxes
    Boxes --> Extract["Extract each photo from the full scan"]
```

- **Prepare** (`PhotoDetector.Prepare`): the scan is padded with its background colour so photos touching the
  edge still form closed shapes, and the scanner's bezel is painted over.
- **Background** (`BackgroundAnalyzer`): the background colour is the median of eight spots a little inside the
  edges, which ignores a photo lying in a corner. On a light scanner bed with a dark album page on it, the bed and
  the page's edge count as background, and the page's colour is sampled inside its edge. Hue is ignored on
  near-grey backgrounds, where it is only noise. **Pick Color** in the app sets the background by hand instead.
- **Foreground masks** (`ForegroundMaskGenerator`): pixels far enough from the background colour, combined with
  Canny edges and cleaned with morphology scaled to the scan's resolution, so narrow gaps between photos stay
  open. Brightness tolerance grows on light backgrounds to absorb lid shadows. Six tolerances around the chosen
  one are tried side by side, to catch low-contrast photos; when none finds anything, a mask by brightness alone
  (Otsu) is used.
- **Shapes and resolution** (`CandidateExtractor`, `CandidateResolutionFilter`): each contour becomes a rotated
  rectangle, scored by how convex and how rectangular it is, so a merged blob of two photos loses to the two
  photos. Overlaps are measured on the actual shapes, so tilted neighbours are allowed and duplicates are not.
- **Album pages** (`PageSplitter`): on a cream or pink page the page itself stands out more than its faded photos,
  so detection can take the whole page as one photo. Such a page is searched again against its own paper, and as
  a last resort its photos are taken as the rectangular holes in the paper.

### Auto-Tune

`AutoTuneService` tries every combination of 5 background tolerances, 4 Canny thresholds and 4 minimum sizes (80
in all), side by side; when none finds enough photos, the brightness-only mask is tried with each Canny threshold and
minimum size too. Each is scored on whether it finds the expected number of photos, how much of the scan they cover
and how alike their shapes are, and the best wins. In the
app, a new scan is auto-tuned when its first detection covers little of the scan; the settings found are kept per
scan, so tuning one scan never changes another.

### Find Photo

Clicking a spot on the scan that isn't in a box runs `PhotoAtPointLocator`. The click says a photo is there, which
automatic detection never knows, so it tries every detection setting (as Auto-Tune does, in parallel) and keeps
only shapes that contain the point. The scan's other photos are painted over first, so the clicked photo can't merge
with them. A white-bordered print whose border is close to the page's colour is found whole, border included.

## From box to photo

- **Extraction** (`PhotoExtractionEngine`): only the box's region is cut from the full-resolution scan and warped
  upright with cubic interpolation, never the whole scan. Boxes within 1.5° of straight are snapped to an exact
  rectangle, which avoids resampling blur.
- **Orientation** (`AutoOrientationService`): faces first. The YuNet model (embedded) looks for faces in the four
  right-angle turns of a small copy of the photo, and checks each face's landmarks (eyes above nose above mouth,
  level eyes). A confident face decides the turn. Without one, a scene score looks for sky over land or water at
  the top and vegetation or water at the bottom, and only a strong, clear-cut winner turns the photo. Otherwise the
  photo stays as it was placed, since turning an upright photo the wrong way is worse than leaving a sideways one.
- **Refine and border trim** (`EdgeRefinementService`): finds the picture inside a print's white or cream border,
  and any sliver of scanner bed or album page around it. It only trims when all four sides show a clean border, so
  photos without one are never cut into.

## Restoration and export

The Finish stage, and the CLI's restore stage, turn a cropped photo into its final file (`RestoreStage`):

1. **Repairs** (`PhotoRepairService`): repair-brush strokes, stored per photo in `session.json` as fractions of the
   photo's size, so they apply the same to the preview and the full export. Quick fill is Telea inpainting with
   the surrounding grain added back. AI fill cuts each damaged area out with its surroundings, fills it with LaMa at
   512×512, scales it back and replaces only the painted pixels. The LaMa model is downloaded once from a pinned
   revision, checked against its SHA-256, and stored per user (`AiModelStore`).
2. **Border trim**, when on, automatic or set by hand.
3. **Restoration** (`PhotoRestorationService`), according to the photo's kind (`PhotoStyleClassifier`: black &
   white, sepia, faded colour, colour, told from how its colours vary): damped grey-world white balance with
   limited gains, a levels stretch and CLAHE on lightness only (so casts aren't amplified), and vibrance that spares
   skin tones. Black-and-white and sepia prints skip white balance and saturation, keeping their tone, unless set
   to neutral grey. Then the manual adjustments.
4. **Dust removal**: black-hat and top-hat filters find dark hairs and light specks at a size scaled to the
   resolution; a speck is only removed when it stands alone, so eyes, outlines and text are left alone.
5. **Export** (`PhotoExporter`): JPEG or PNG, the scan's DPI kept, and EXIF `DateTimeOriginal`, description and
   photographer written (PNG text chunks for PNG), so photo libraries sort old prints by when they were taken. Names
   come from the pattern's tokens (`FileNameTemplateHelper`); `{type}` is numbered so a folder sorts black and white,
   sepia, then colour. Several photos are restored side by side and written in order.

## The app

The app is a start screen and three stages: **1 Scan** (`RawScans/`) → **2 Crops** (`Cropped/`) → **3 Finish**
(`Final/`). `MainWindow` is the shell: the top bar with the stages and Settings menu, the overlays, autosave,
keyboard routing, and project-level work, split into partial files by concern (`MainWindow.Scanning.cs`,
`MainWindow.Export.cs`, `MainWindow.Archive.cs` ...).

Each screen's state and logic live in a view-model (CommunityToolkit.Mvvm) that reaches the window only through a
small host interface, so view-models are tested without any UI:

| Screen | View | View-model | Host interface |
|---|---|---|---|
| Start screen | `Views/Overlays/StartView` | `StartViewModel` | `IStartHost` |
| Scan stage | `Views/Stages/ScanStageView` | `ScanStageViewModel` | `IStageHost` |
| Crops stage | `Views/Stages/CropsStageView` | `CropsStageViewModel` (`.Editing`, `.Photos`) | `ICropsStageHost`; the view asks the window through `ICropsViewActions` |
| Finish stage | `Views/Stages/FinishStageView`, `CompareImageViewer` | `FinishStageViewModel` (`.Editor`, `.Export`, `.Types`), `FinishPhotoViewModel` | `IStageHost` |
| Review mode | `Views/Overlays/ReviewView` | `ReviewViewModel` | `IReviewHost` |
| Refine mode | `Views/Overlays/RefineView` | `RefineViewModel` | `IRefineHost` |
| Send to archive | `Views/Dialogs/ArchiveWindow` | `ArchiveViewModel` | `IArchiveHost` |
| Offline gallery | `Views/Dialogs/OfflineGalleryWindow` | `OfflineGalleryViewModel` | `IOfflineGalleryHost` |

Other dialogs (`HelpWindow`, `ScannerConfigDialog`, `ExportSettingsDialog`, `CustomColorDialog`) are plain windows.

`CropsStageViewModel` owns the open scan and navigation, the detection settings, the background look-ahead that
detects the next scans in advance (`LookaheadPlan`), box editing in scan pixels (`PressAt`/`DragTo`/`Release`/
`ClickAt`, geometry in `BoxEditMath`) and the photo list (`CropPhotoItem`, selection, delete and rotate with undo).
The view's code-behind only maps the pointer to scan pixels, zooms and draws the selection rectangle.

Boxes, handles and badges are drawn by `Controls/CropBoxOverlay` over the untouched scan, from the same
`CropBoxGeometry` that hit-testing uses, so dragging a box only repaints the overlay. Line widths and handles scale
with the scan's resolution, so they look the same at 150 or 1200 DPI. `Controls/Magnifier` shows the edge under the
pointer while dragging.

Services under `Services/` cover settings (`SettingsManager`), recent projects, localization (English, Spanish,
Catalan), undo history, crash reports and the conversion of OpenCV images to Avalonia bitmaps
(`MatBitmapConverter`), which copies pixels straight into the bitmap's memory instead of encoding and decoding.

## Offline gallery

`PhotoCropper.OfflineAlbumCreator` writes one `gallery.html` into a folder of photos. `GalleryScan` walks the
folder tree (every folder with images is an album, parents before subfolders, names in natural order), and
`GalleryBuilder` writes the album list into the page, with the HTML, CSS and JavaScript from its embedded templates
(`classic.html` or `album.html`, plus `shared.css`, `gallery.js` and `viewer.html`). Photos are referenced by
relative paths, so the folder can be zipped or copied anywhere and the page opened from disk, with no server. A page
opened from disk can't list folders, which is why the gallery is built again after photos change. The page records
its look in a `<meta name="gallery-style">` tag, so building it again keeps it.

## Memory and performance

Scans at 600 DPI and above are large, and most of the memory is unmanaged (OpenCV `Mat`s, Skia bitmaps), which
the garbage collector doesn't see:

- Every `Mat` and bitmap is disposed on every path, including errors; the analyzers (`CA2000`) and warnings as
  errors enforce it.
- Undo history is bounded to 30 actions and disposes the images of the actions it drops.
- Detection works on the scaled-down copy; only extraction touches the full-resolution scan, one box at a time.
- Independent work runs in parallel: detection passes, Auto-Tune's combinations, Find Photo's settings, the
  extraction of several photos, and the restoration of several photos at export, whose files are then written in
  order so names never change with timing.
- Scans are kept on disk, not in memory; the app holds the open scan and the ones detected ahead.
