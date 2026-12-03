using PhotoCropper.Cli.Models;
using PhotoCropper.OfflineAlbumCreator;
using PhotoCropper.OfflineAlbumCreator.Models;
using Spectre.Console;

namespace PhotoCropper.Cli.Services;

/// <summary>
/// --gallery: writes an offline gallery page (gallery.html) into a photo folder, its subfolders as albums.
/// The family opens it by double-clicking; it is built again after the photos change.
/// </summary>
internal static class GalleryProcessor
{
    /// <summary>How many skipped files are listed before the rest are only counted.</summary>
    private const int MaxListedSkipped = 20;

    public static int Execute(CliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        string folder = options.GalleryDirectory ?? throw new ArgumentException("No gallery folder given.", nameof(options));

        // Built again without --style, a gallery keeps its look.
        GalleryStyle style = options.GalleryStyle ?? GalleryBuilder.ExistingStyle(folder) ?? GalleryStyle.Classic;

        GalleryResult result;
        try
        {
            result = GalleryBuilder.Build(folder, options.GalleryTitle, style);
        }
        catch (DirectoryNotFoundException)
        {
            AnsiConsole.MarkupLine($"[bold red]Error:[/] Folder not found: {Markup.Escape(Path.GetFullPath(folder))}");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AnsiConsole.MarkupLine($"[bold red]Error:[/] Could not write the gallery: {Markup.Escape(ex.Message)}");
            return 1;
        }

        AnsiConsole.MarkupLine($"[green]Gallery written:[/] {Markup.Escape(result.OutputPath)}");
        AnsiConsole.MarkupLine($"{result.AlbumCount} albums, {result.PhotoCount} photos, {style} style.");
        if (result.PhotoCount == 0)
        {
            AnsiConsole.MarkupLine("[bold yellow]Warning:[/] No photos found (JPEG, PNG, WebP, GIF, AVIF or BMP).");
        }

        if (result.Unsupported.Count > 0)
        {
            AnsiConsole.MarkupLine(
                $"[yellow]Skipped {result.Unsupported.Count} files that browsers can't show[/] (convert them to JPEG to include them):");
            foreach (string file in result.Unsupported.Take(MaxListedSkipped))
            {
                AnsiConsole.MarkupLine($"  [grey]{Markup.Escape(file)}[/]");
            }
            if (result.Unsupported.Count > MaxListedSkipped)
            {
                AnsiConsole.MarkupLine($"  [grey]... and {result.Unsupported.Count - MaxListedSkipped} more[/]");
            }
        }

        AnsiConsole.MarkupLine("[grey]Share the whole folder; run this again after adding or removing photos.[/]");
        return 0;
    }
}
