# PhotoCropper

**Turn scanned album pages into straight, restored, well-named photos.** Put several prints on the scanner,
and PhotoCropper finds each one, straightens it, turns it upright, restores its faded colours and saves it as
its own file. Everything runs on your computer: no account, no uploads.

[![Latest release](https://img.shields.io/github/v/release/Atm0n/PhotoCropper?label=download)](https://github.com/Atm0n/PhotoCropper/releases/latest)
[![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux-blue)](#download)
[![License: GPL v3](https://img.shields.io/badge/license-GPLv3-green)](LICENSE)

![An album page as scanned, and the four restored photos PhotoCropper made from it](docs/images/hero-before-after.webp)

<sub>Sample photos: public domain, see [image credits](docs/images/CREDITS.md).</sub>

## Download

Latest version: **3.5.0** ([what's new](CHANGELOG.md#350---2026-12-02))

| | Download | Notes |
|---|---|---|
| **Windows** | [**Installer** (.exe)](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-Windows-Setup.exe) | For 64-bit Windows. Adds Start menu shortcuts, and optionally the command line to `PATH`. |
| | [Portable app (.zip)](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-GUI-Windows.zip) · [Command line (.zip)](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-CLI-Windows.zip) | Unzip and run, nothing installed. |
| **Linux** | [**AppImage**](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-x86_64.AppImage) | Runs on most distributions: `chmod +x` it, then open it. |
| **Debian / Ubuntu** | [**.deb package**](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-linux-x64.deb) | `sudo apt install ./PhotoCropper-3.5.0-linux-x64.deb`. Adds a menu entry and the `photocropper` and `photocropper-cli` commands. |
| | [Portable app (.zip)](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-GUI-Linux.zip) · [Command line (.zip)](https://github.com/Atm0n/PhotoCropper/releases/download/v3.5.0/PhotoCropper-3.5.0-CLI-Linux.zip) | Unzip and run, nothing installed. |

Nothing else to install: the .NET runtime is included. The app checks for new versions and tells you when there
is one. Past versions are on the [releases page](https://github.com/Atm0n/PhotoCropper/releases), and what changed
in each one is in the [changelog](CHANGELOG.md).

## Get started

**New to PhotoCropper? Follow the [tutorial](docs/TUTORIAL.md).** It takes one small album from scanning to
finished photos, with a screenshot of every step.

In short, a project is a folder, and it goes through three stages. Each stage writes its own files and never
changes the ones before it, so you can go back at any time. Everything is saved as you go.

| 1 Scan → `RawScans/` | 2 Crops → `Cropped/` | 3 Finish → `Final/` |
|---|---|---|
| [![Scan stage](docs/images/02-scan-stage.webp)](docs/TUTORIAL.md#2-scan-the-pages) | [![Crops stage](docs/images/03-crops-stage.webp)](docs/TUTORIAL.md#3-check-the-crops) | [![Finish photo editor](docs/images/11-finish-editor.webp)](docs/TUTORIAL.md#4-restore-and-finish) |
| Scan pages with your flatbed scanner (`F5`) or import scan files. Each scan shows the photos found on it, so a bad page can be rescanned straight away. | Photos are found automatically. Fix the few boxes that need it: click a missed photo, drag a corner, rotate. | Restore colours, remove dust, repair damage, then export as JPEG or PNG with the date in the metadata. |

When an album is done, **Send to archive** copies its photos into your family archive, and **Create offline
gallery** turns any folder of photos into a page anyone can open in a browser, with no internet or install.

## Features

- **Finds every photo on the page**: on a white scanner bed or on coloured, light or dark album pages, tilted,
  touching the edge, or close together. Click a missed photo to box it, or let **Auto-Tune** find settings for a
  hard scan.
- **Straight and upright**: photos are straightened without blurring them, and turned upright by their faces or
  sky. Check them all full-size in **Review mode**.
- **Restoration per kind of print**: each photo is recognised as black & white, sepia, faded colour or colour, and
  **Suggested by type** gives each one the right preset. Fix colour casts, contrast and faded colours, remove dust
  and hairs, trim white borders, or adjust by hand, comparing before and after.
- **Repair brush**: paint over scratches, stains and tears. Quick fill for small damage; optional AI fill
  ([LaMa](https://github.com/advimman/lama), a one-time 208 MB download that runs locally) for large areas.
- **Files that sort themselves**: photos are named after the album, the kind of print and where they were on the
  scan (`Family album_1 BW_0002_001.jpg`), with the year and description written into their metadata.
- **Safe by design**: scans are kept exactly as scanned, every edit is saved immediately, a crash loses nothing,
  and only changed photos are exported again.
- **Scanner support** through [NAPS2](https://www.naps2.com/sdk): TWAIN and WIA on Windows, SANE and network
  (eSCL/AirScan) scanners on Linux.
- **Command line** for unattended batches, sharing projects with the app ([CLI guide](docs/CLI.md)).
- English, Spanish and Catalan; light and dark themes; colour-blind friendly box colours.

## Documentation

| | |
|---|---|
| [Tutorial](docs/TUTORIAL.md) | Step-by-step walkthrough of a whole album, plus tips and every keyboard shortcut. |
| [Command line](docs/CLI.md) | Batch processing, the pipeline stages, projects, galleries, and every option. |
| [Architecture](docs/ARCHITECTURE.md) | How it works inside: projects, the detection pipeline, orientation, restoration, the GUI's structure. |
| [Development](docs/DEVELOPMENT.md) | Building, testing, code standards, releasing and packaging. |
| [Changelog](CHANGELOG.md) | What changed in each release. |

In the app, press `F1` for the full help.

## Building from source

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). Then:

```bash
dotnet build
dotnet run --project src/PhotoCropper.Gui    # the app
dotnet run --project src/PhotoCropper.Cli -- --help    # the command line
```

See [Development](docs/DEVELOPMENT.md) for tests, publishing and how contributions are made.

## Acknowledgements

PhotoCropper is built on [Avalonia UI](https://avaloniaui.net/), [OpenCvSharp](https://github.com/shimat/opencvsharp)
(OpenCV), [NAPS2.Sdk](https://www.naps2.com/sdk) and [ONNX Runtime](https://github.com/microsoft/onnxruntime). Faces
are found with the [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) model by
Shiqi Yu and the OpenCV Zoo contributors (MIT), and AI fill uses [LaMa](https://github.com/advimman/lama) by Roman
Suvorov et al., Samsung AI Center (Apache 2.0), exported to ONNX by [Carve](https://huggingface.co/Carve/LaMa-ONNX).

Every download includes [`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt) with each bundled component's
copyright and full license text.

## License

PhotoCropper is free software under the [GNU General Public License v3.0](LICENSE).
