# Development

How to build, test and release PhotoCropper. For how the code is organised, see [Architecture](ARCHITECTURE.md).

## Prerequisites

- The [.NET 11 SDK](https://dotnet.microsoft.com/download).
- **Linux**: the native libraries OpenCV, Avalonia and scanning need, listed in
  [`.github/linux-packages.txt`](../.github/linux-packages.txt):

  ```bash
  grep -v '^#' .github/linux-packages.txt | xargs sudo apt-get install -y --no-install-recommends
  ```

## Build and run

```bash
dotnet build                                          # the whole solution (PhotoCropper.slnx)
dotnet run --project src/PhotoCropper.Gui             # the app
dotnet run --project src/PhotoCropper.Cli -- --help   # the command line
```

The app keeps its settings in `%AppData%/PhotoCropper/settings.json` (`~/.config/PhotoCropper` on Linux), crash
reports in `%LocalAppData%/PhotoCropper/logs`, and the optional AI fill model in
`%LocalAppData%/PhotoCropper/models` (`~/.local/share/PhotoCropper/...` on Linux).

## Solution layout

| Project | What it is |
|---|---|
| `src/PhotoCropper.Core` | The engine: detection, extraction, orientation, restoration, export, projects, scanning. No UI. |
| `src/PhotoCropper.Gui` | The desktop app (Avalonia, MVVM with CommunityToolkit.Mvvm). |
| `src/PhotoCropper.Cli` | The command line (Spectre.Console). |
| `src/PhotoCropper.OfflineAlbumCreator` | Writes the offline `gallery.html` for a folder of photos; used by the app and the CLI. |
| `tests/PhotoCropper.*.Tests` | One test project per project above (xUnit v3 with Shouldly). |
| `tests/PhotoCropper.TestHelpers` | Shared helpers: synthetic scans (tilted, touching the edge, low contrast, blemished...), temporary folders, seeded randomness. |
| `tools/PhotoCropper.SampleScans` | Generates synthetic sample scans; the release pipeline smoke-tests the packages with them. |
| `packaging/` | The Windows installer (Inno Setup), the Linux `.deb` and AppImage scripts, and the smoke tests. |

## Tests

The test projects run on Microsoft.Testing.Platform, so each one is an executable:

```bash
dotnet run --project tests/PhotoCropper.Core.Tests
dotnet run --project tests/PhotoCropper.Cli.Tests
dotnet run --project tests/PhotoCropper.Gui.Tests
dotnet run --project tests/PhotoCropper.OfflineAlbumCreator.Tests
```

`dotnet test` runs them all as well. CI runs them on Windows and Linux with `-parallelMode none`; on Linux the GUI
tests run under `xvfb-run`. The GUI tests use a temporary settings file, so they never touch your own settings.

## Code standards

The build enforces them; a warning fails it.

- **Warnings are errors**, with every analyzer on (`TreatWarningsAsErrors`, `AnalysisLevel` `latest-All`) and code
  style checked during the build (`EnforceCodeStyleInBuild`, rules in [`.editorconfig`](../.editorconfig)). Run
  `dotnet format` before committing.
- **Fix findings, don't suppress them.** No `#pragma warning disable`, `[SuppressMessage]` or `NOSONAR`. The one
  scoped rule is `CA2007` (`ConfigureAwait`), which applies to libraries only, so the apps resume on the UI thread.
- **Native memory is disposed on every path.** OpenCV `Mat`s and Avalonia bitmaps hold unmanaged memory: use
  `using`, dispose on errors as well, and keep undo history bounded (it disposes what it evicts).
- **Catch only expected errors.** Code that carries on after a failure filters on the errors it expects
  (`catch (Exception ex) when (ExpectedErrors.IsImageError(ex))`), never a bare `catch (Exception)`, so a bug still
  surfaces.
- No `#region`; small, single-purpose classes; nullable reference types on.

## Contributing

- Work on a branch and open the pull request against **`developer`**, never `main`. `main` only receives
  `developer` when a release is made.
- CI ([`ci.yml`](../.github/workflows/ci.yml)) builds and tests every pull request on Windows and Linux.
- Add user-visible changes to the `[Unreleased]` section of the [changelog](../CHANGELOG.md), written for users:
  what changed for them, not how.
- When the UI changes, update the [tutorial](TUTORIAL.md) and its screenshots in `docs/images/` (WebP).

## Releases

1. On `developer`, set `<Version>` in [`Directory.Build.props`](../Directory.Build.props) and move the changelog's
   `[Unreleased]` entries under the new version.
2. Merge `developer` into `main`, and tag the merge `vX.Y.Z`.
3. Pushing the tag runs the [release pipeline](../.github/workflows/release.yml):
   - the CI tests, on Windows and Linux;
   - self-contained single-file builds of the app and the CLI for `win-x64` and `linux-x64`, packaged as `.zip`
     archives, the Windows installer, the `.deb` and the AppImage;
   - smoke tests that install each package on a clean machine and run it on generated sample scans;
   - the GitHub release with all the files. The installers are also uploaded without the version in their name
     (`PhotoCropper-Windows-Setup.exe`, `PhotoCropper-x86_64.AppImage`, `PhotoCropper-linux-x64.deb`), which is
     what the README's download links point to through `releases/latest/download/`.

The pipeline can also be run by hand (Actions → Release Pipeline → Run workflow): it builds, packages and
smoke-tests without publishing anything.

To build the same files locally (here for Linux; use `win-x64` for Windows, and
`iscc /DMyAppVersion=X.Y.Z packaging/windows/PhotoCropper.iss` for the installer):

```bash
dotnet publish src/PhotoCropper.Gui -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish/gui/linux-x64
dotnet publish src/PhotoCropper.Cli -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish/cli/linux-x64
bash packaging/linux/build-deb.sh X.Y.Z          # into publish/installer
bash packaging/linux/build-appimage.sh X.Y.Z
```
