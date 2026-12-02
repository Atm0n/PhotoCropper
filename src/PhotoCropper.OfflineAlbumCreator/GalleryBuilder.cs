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

    private const string TemplateResourcePrefix = "PhotoCropper.OfflineAlbumCreator.gallery-";
    private const string DataPlaceholder = "/*DATA*/null";

    /// <summary>Where each page takes the parts every style shares, and the resource each comes from.</summary>
    private static readonly (string Placeholder, string Resource)[] SharedParts =
    [
        ("/*SHARED_CSS*/", "PhotoCropper.OfflineAlbumCreator.shared.css"),
        ("<!--VIEWER-->", "PhotoCropper.OfflineAlbumCreator.viewer.html"),
        ("/*GALLERY_SCRIPT*/", "PhotoCropper.OfflineAlbumCreator.gallery.js")
    ];

    /// <summary>Every page says which style it is, in its head: <c>&lt;meta name="gallery-style" content="album"&gt;</c>.</summary>
    private const string StyleMarker = "<meta name=\"gallery-style\" content=\"";

    /// <summary>How much of an existing page is read to find its style; the marker is in its head.</summary>
    private const int StyleMarkerSearchLength = 4096;

    /// <summary>Scans <paramref name="root"/> and writes the gallery page into it, replacing an earlier one.</summary>
    /// <param name="root">The folder whose subfolders become albums.</param>
    /// <param name="title">The gallery's title; the folder's name when null or blank.</param>
    /// <param name="style">How the page looks.</param>
    /// <param name="fileName">The page's file name, written inside <paramref name="root"/>.</param>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    public static GalleryResult Build(string root, string? title = null, GalleryStyle style = GalleryStyle.Classic, string fileName = DefaultFileName) =>
        Write(Scan(root, title), style, fileName);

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
    /// <param name="style">How the page looks.</param>
    /// <param name="fileName">The page's file name, written inside the root folder.</param>
    public static GalleryResult Write(GalleryContent content, GalleryStyle style = GalleryStyle.Classic, string fileName = DefaultFileName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (!Enum.IsDefined(style)) throw new ArgumentOutOfRangeException(nameof(style), style, "Unknown gallery style.");

        string html = LoadTemplate(style).Replace(DataPlaceholder, ToJson(content), StringComparison.Ordinal);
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

    /// <summary>
    /// The style of the gallery page already in <paramref name="root"/>, so building it again can keep its look;
    /// null when there is none, or it can't be read or doesn't say.
    /// </summary>
    public static GalleryStyle? ExistingStyle(string root, string fileName = DefaultFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        string path = Path.Combine(root, fileName);
        string head;
        try
        {
            if (!File.Exists(path)) return null;
            using var reader = new StreamReader(path);
            var buffer = new char[StyleMarkerSearchLength];
            head = new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        int start = head.IndexOf(StyleMarker, StringComparison.Ordinal);
        if (start < 0) return null;
        start += StyleMarker.Length;
        int end = head.IndexOf('"', start, StringComparison.Ordinal);
        if (end < 0) return null;
        return Enum.TryParse(head.AsSpan(start, end - start), ignoreCase: true, out GalleryStyle style) && Enum.IsDefined(style)
            ? style
            : null;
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

    /// <summary>
    /// The page for <paramref name="style"/>, with the parts every style shares (styles, photo viewer, script) put
    /// in place of their placeholders.
    /// </summary>
    private static string LoadTemplate(GalleryStyle style)
    {
        string template = LoadResource(TemplateResourcePrefix + (style == GalleryStyle.Album ? "album" : "classic") + ".html");
        foreach ((string placeholder, string resource) in SharedParts)
        {
            if (!template.Contains(placeholder, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The gallery template has no {placeholder} placeholder.");
            }
            template = template.Replace(placeholder, LoadResource(resource).TrimEnd(), StringComparison.Ordinal);
        }
        if (!template.Contains(DataPlaceholder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The gallery template has no {DataPlaceholder} placeholder.");
        }
        return template;
    }

    private static string LoadResource(string resource)
    {
        using Stream stream = typeof(GalleryBuilder).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The gallery template ({resource}) is missing from the program.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
