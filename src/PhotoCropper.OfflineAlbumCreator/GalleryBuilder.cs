using System.Text;
using System.Text.Json;
using PhotoCropper.OfflineAlbumCreator.Models;

namespace PhotoCropper.OfflineAlbumCreator;

/// <summary>What <see cref="GalleryBuilder.Write"/> wrote.</summary>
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
    public static GalleryResult Build(string root, string? title = null, string fileName = DefaultFileName) =>
        Write(Scan(root, title), fileName);

    /// <summary>Finds the albums and photos in <paramref name="root"/> without writing anything.</summary>
    /// <param name="root">The folder whose subfolders become albums.</param>
    /// <param name="title">The gallery's title (and the name of the album of photos directly in the root); the folder's name when null or blank.</param>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    public static GalleryContent Scan(string root, string? title = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        root = Path.GetFullPath(root);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Folder not found: {root}");
        title = string.IsNullOrWhiteSpace(title) ? DefaultTitle(root) : title.Trim();

        var scan = new GalleryScan(root, title);
        scan.Collect();
        return new GalleryContent(root, title, scan.Albums, scan.Unsupported);
    }

    /// <summary>Writes the page for <paramref name="content"/> into its root folder, replacing an earlier one.</summary>
    /// <param name="content">What to show, from <see cref="Scan"/> (possibly changed since).</param>
    /// <param name="fileName">The page's file name, written inside the root folder.</param>
    public static GalleryResult Write(GalleryContent content, string fileName = DefaultFileName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        string html = LoadTemplate().Replace(DataPlaceholder, ToJson(content), StringComparison.Ordinal);
        string outputPath = Path.GetFullPath(Path.Combine(content.Root, fileName));
        File.WriteAllText(outputPath, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return new GalleryResult(outputPath, content.Albums.Count, content.PhotoCount, content.Unsupported);
    }

    /// <summary>The title a gallery gets when none is given: its folder's name.</summary>
    public static string DefaultTitle(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        return new DirectoryInfo(Path.GetFullPath(root)).Name;
    }

    private static string ToJson(GalleryContent content)
    {
        // Utf8JsonWriter's default encoder escapes <, > and &, so names can't close the <script> the JSON sits in.
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteString("title", content.Title);
            json.WriteStartArray("albums");
            foreach (Album album in content.Albums)
            {
                json.WriteStartObject();
                json.WriteString("name", album.Name);
                json.WriteString("path", album.Path);
                json.WriteStartArray("photos");
                foreach (string photo in album.Photos) json.WriteStringValue(photo);
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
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
