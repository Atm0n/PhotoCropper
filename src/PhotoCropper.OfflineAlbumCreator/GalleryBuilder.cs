using System.Text;

namespace PhotoCropper.OfflineAlbumCreator;

/// <summary>What <see cref="GalleryBuilder.Build"/> wrote.</summary>
/// <param name="OutputPath">The gallery page's full path.</param>
/// <param name="AlbumCount">Folders that hold photos.</param>
/// <param name="PhotoCount">Photos across every album.</param>
/// <param name="Unsupported">Photos browsers can't show (HEIC, TIFF, RAW), left out; paths relative to the root.</param>
public sealed record GalleryResult(string OutputPath, int AlbumCount, int PhotoCount, IReadOnlyList<string> Unsupported);

/// <summary>
/// Writes an offline photo gallery: one HTML page, in the root folder, that shows every folder holding images as an album.
/// The page uses relative paths, so the whole folder can be zipped or copied and opened by double-clicking the page - no server.
/// A page opened from disk can't list folders, so the album list is written into it: build it again after changing the photos.
/// </summary>
public static class GalleryBuilder
{
    public const string DefaultFileName = "gallery.html";

    private const string TemplateResource = "PhotoCropper.OfflineAlbumCreator.gallery.html";
    private const string DataPlaceholder = "/*DATA*/null";

    /// <summary>Scans <paramref name="root"/> and writes the gallery page into it, replacing an earlier one.</summary>
    /// <param name="root">The folder whose subfolders become albums.</param>
    /// <param name="title">The gallery's title; the folder's name when null or blank.</param>
    /// <param name="fileName">The page's file name, written inside <paramref name="root"/>.</param>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    public static GalleryResult Build(string root, string? title = null, string fileName = DefaultFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        root = Path.GetFullPath(root);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Folder not found: {root}");
        if (string.IsNullOrWhiteSpace(title)) title = new DirectoryInfo(root).Name;

        var scan = new GalleryScan(root, title);
        scan.Collect();

        string html = LoadTemplate().Replace(DataPlaceholder, scan.ToJson(), StringComparison.Ordinal);
        string outputPath = Path.GetFullPath(Path.Combine(root, fileName));
        File.WriteAllText(outputPath, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return new GalleryResult(outputPath, scan.Albums.Count, scan.Albums.Sum(a => a.Photos.Count), scan.Unsupported);
    }

    private static string LoadTemplate()
    {
        using Stream stream = typeof(GalleryBuilder).Assembly.GetManifestResourceStream(TemplateResource)
            ?? throw new InvalidOperationException($"The gallery template ({TemplateResource}) is missing from the program.");
        using var reader = new StreamReader(stream);
        string template = reader.ReadToEnd();
        if (!template.Contains(DataPlaceholder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The gallery template has no {DataPlaceholder} placeholder.");
        }
        return template;
    }
}
