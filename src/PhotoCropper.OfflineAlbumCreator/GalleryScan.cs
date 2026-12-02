using System.Text;
using System.Text.Json;
using PhotoCropper.OfflineAlbumCreator.Models;

namespace PhotoCropper.OfflineAlbumCreator;

/// <summary>Walks the folder tree: every folder with images becomes an album, parents before their subfolders.</summary>
internal sealed class GalleryScan(string root, string title)
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".avif", ".bmp",
    };

    // Common photo formats that browsers (other than Safari, for HEIC) can't display.
    private static readonly HashSet<string> UnsupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".heic", ".heif", ".tif", ".tiff", ".cr2", ".cr3", ".nef", ".arw", ".dng", ".raf", ".orf", ".rw2",
    };

    private static readonly EnumerationOptions Options = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = true,
    };

    public List<Album> Albums { get; } = [];

    public List<string> Unsupported { get; } = [];

    public void Collect() => Collect(root);

    public string ToJson()
    {
        // Utf8JsonWriter's default encoder escapes <, > and &, so names can't close the <script> the JSON sits in.
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteString("title", title);
            json.WriteStartArray("albums");
            foreach (Album album in Albums)
            {
                json.WriteStartObject();
                json.WriteString("name", album.Name);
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

    private void Collect(string dir)
    {
        var photos = new List<string>();
        foreach (string file in Directory.EnumerateFiles(dir, "*", Options))
        {
            if (IsDotName(file)) continue;
            string ext = Path.GetExtension(file);
            if (ImageExtensions.Contains(ext)) photos.Add(Relative(file));
            else if (UnsupportedExtensions.Contains(ext)) Unsupported.Add(Relative(file));
        }

        if (photos.Count > 0)
        {
            photos.Sort(NaturalComparer.Instance);
            string name = dir == root ? title : Relative(dir).Replace("/", " / ", StringComparison.Ordinal);
            Albums.Add(new Album(name, photos));
        }

        var subfolders = Directory.EnumerateDirectories(dir, "*", Options).Where(d => !IsDotName(d)).ToList();
        subfolders.Sort(NaturalComparer.Instance);
        foreach (string sub in subfolders) Collect(sub);
    }

    // Hidden the Unix way (.git, .thumbnails), which Windows doesn't mark as hidden.
    private static bool IsDotName(string path) => Path.GetFileName(path).StartsWith('.', StringComparison.Ordinal);

    private string Relative(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
}
