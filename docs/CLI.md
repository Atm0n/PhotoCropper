# Command line

The command line does what the app does, unattended: it finds the photos on a folder of scans, crops, straightens
and restores them. It can also work on an app project (so the app and the command line share work), restore photos
that were cropped elsewhere, and create an offline gallery.

## Running it

| Installed with | Command |
|---|---|
| Windows installer, with *Add PhotoCropper CLI to PATH* ticked | `photocropper-cli` (also in the Start menu: *PhotoCropper CLI*) |
| Debian / Ubuntu package | `photocropper-cli` |
| Portable `.zip` (CLI) | `PhotoCropper.Cli.exe` (Windows) or `./PhotoCropper.Cli` (Linux) in the unzipped folder |
| Source code | `dotnet run --project src/PhotoCropper.Cli -- <arguments>` |

The examples below use `photocropper-cli`.

Run it with no arguments in a terminal, or with `--wizard`, and it asks what to do step by step: crop and restore
in one go, crop only, restore already-cropped photos, or add scans to an app project.

## Examples

```bash
# Every scan in a folder and its subfolders: photos go to D:\Scans\cropped
photocropper-cli D:\Scans -r

# PNG files in another folder, searching for better detection settings on scans that need it
photocropper-cli D:\Scans -o D:\Photos -f PNG --auto-tune

# Copy the scans where no photo was found to a folder, to look at later
photocropper-cli D:\Scans --copy-undetected D:\NeedsReview

# Two steps: crop everything first (lossless PNG, no colour changes), restore later
photocropper-cli D:\Scans --stage crop -o D:\Cropped
photocropper-cli D:\Cropped --stage restore -o D:\Final

# Restore photos that were cropped elsewhere (no detection), dated 1975
photocropper-cli D:\OldPhotos --stage restore --year 1975

# Work on an app project: add new scans, keep the boxes edited in the app, write Cropped/ and Final/
photocropper-cli --project "D:\Albums\Grandma" D:\NewScans

# Make an offline gallery of a folder of photos, in the photo-album look
photocropper-cli --gallery D:\Archive --title "Family photos" --style album
```

## Stages and projects

The pipeline has the same stages as the app:

- `--stage all` (the default) finds the photos, crops, straightens, turns them upright, restores and exports them.
- `--stage crop` stops after cropping: lossless PNGs with geometry fixes only, as the app's `Cropped/` folder.
- `--stage restore` skips detection: it restores existing photo files (colours, dust, border trim, metadata) and
  keeps their names unless `-p` is given.

With `--project <folder>` the command line works on a PhotoCropper project (one is created if the folder isn't
one yet). Scans given are added to `RawScans/`; boxes saved in the app are kept, and the other scans are detected
(scans with low coverage are auto-tuned, as in the app). `Cropped/`, `Final/` and `session.json` are updated, and
photos are named with the project pattern `{project}_{type}_{scan}_{index:03}`. Scans where nothing was found
stay flagged and are tried again on the next run. Don't run it on a project that is open in the app: the project
is locked while the app has it open.

## Offline gallery

`--gallery <folder>` writes `gallery.html` into a folder of photos; every folder with photos in it becomes an
album, and subfolders appear inside their parent album. Share the whole folder (zip, USB stick, shared drive) and
anyone can open `gallery.html` in a browser, on a computer or phone, with no internet and nothing to install. Run
it again after adding or removing photos. HEIC, TIFF and RAW files, which browsers can't show, are listed and left
out.

## File names

`-p` sets the file name pattern. Tokens:

| Token | Becomes |
|---|---|
| `{project}` | The project's name (its folder's name) |
| `{type}` | The kind of print, numbered so they sort in this order: `1 BW`, `2 Sepia`, `3 Colour` (faded colour included) |
| `{scan}` | The number at the end of the scan's file name, e.g. `0002` for `scan_0002.png` |
| `{original}` or `{filename}` | The scan's file name, without extension |
| `{index}`, `{index:02}`, `{index:03}` | The photo's number on its scan, optionally zero-padded |
| `{total}` | How many photos the scan has |
| `{year}`, `{date}` | The year or date given with `--year` / `--date` |

The default is `{original}_{index}`, and `{project}_{type}_{scan}_{index:03}` with `--project`
(`Family album_1 BW_0002_001.jpg`). Exporting again replaces a scan's earlier exports instead of piling up copies.

## All options

| Option | Description | Default |
|---|---|---|
| `<scans...>` or `-i, --input <path>` | Scan files or folders | *required* (except `--project`, `--gallery`, `--wizard`) |
| `-o, --output <dir>` | Output folder | `<scan folder>/cropped`; `<input folder>/restored` with `--stage restore`; `Final/` with `--project` |
| `--project <folder>` | Work on an app project (see [above](#stages-and-projects)) | — |
| `--stage <all\|crop\|restore>` | Which part of the pipeline to run | `all` |
| `-r, --recursive` | Include subfolders of input folders | off |
| `-f, --format <fmt>` | `JPEG` or `PNG` | `JPEG` |
| `-q, --quality <1-100>` | JPEG quality | `100` |
| `-p, --pattern <pat>` | File name pattern (see [File names](#file-names)) | `{original}_{index}` |
| `-s, --sensitivity <0-100>` | Detection sensitivity | `50` |
| `--min-size <percent>` | Smallest photo, as % of the scan | `1` |
| `--max-size <percent>` | Largest photo, as % of the scan | `90` |
| `--min-photos <n>` | Flag scans with fewer photos | `1` |
| `--max-photos <n>` | Flag scans with more photos | no limit |
| `--auto-tune [mode]` | Search for better detection settings: `mismatch` (scans outside `--min/--max-photos`; the mode when none is given), `always`, `low-coverage` or `off` | `low-coverage` with `--project`, else `off` |
| `--min-coverage <percent>` | What counts as low coverage for `low-coverage` | `50` |
| `--copy-undetected <dir>` | Copy scans where no photo was found to this folder | — |
| `--no-restore` | Don't restore colours (white balance, contrast, faded colours) | restore on |
| `--no-dust` | Don't remove dust and hairline scratches | dust removal on |
| `--trim-borders` | Leave out prints' white borders (photos without one are kept whole; not with `--stage crop`) | off |
| `--no-orient` | Don't turn photos upright automatically | orientation on |
| `--year <YYYY>` | Year taken, written to the metadata and `{year}` | — |
| `--date <YYYY-MM-DD>` | Date taken, written to the metadata and `{date}` | — |
| `--desc <text>` | Description written to the metadata | — |
| `--photographer <name>` | Photographer, written to EXIF Artist and PNG Author | — |
| `--gallery <folder>` | Write an offline `gallery.html` into the folder | — |
| `--title <text>` | The gallery's title | the folder's name |
| `--style <classic\|album>` | The gallery's look | the look it already has, else `classic` |
| `-j, --threads <n>` | Scans processed in parallel | half the CPU cores, up to 4 |
| `-w, --wizard` | Ask what to do step by step | — |
| `-y, --yes` | Never ask questions (e.g. whether to auto-tune afterwards) | — |
| `-v, --verbose` | Show every photo found | — |
| `--check-update` | Check for a newer version | — |
| `--version` | Show the version | — |
| `-h, --help` | Show the help | — |

Older option names still work: `--tolerance`, `--canny-low`, `--always-auto-tune`, `--auto-adjust-low-coverage`,
`--auto-orient`/`--no-auto-orient`, `--restore-colors`/`--no-restore-colors`, `--remove-dust`/`--no-remove-dust`,
and the aliases `--naming-pattern`, `--expected-photos`, `--max-expected-photos`, `--description`, `--comment`,
`--artist`, `--author`, `--isolate-undetected`, `--interactive` and `--non-interactive`. Unknown options and invalid
values are reported instead of ignored.

Scans where no photo was found are listed in `undetected_scans.txt`, in the `-o` folder or, without one, next to
the scans.
