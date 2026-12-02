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
            bool isRoot = dir == root;
            Albums.Add(new Album(isRoot ? title : Path.GetFileName(dir), isRoot ? string.Empty : Relative(dir), photos));
        }

        var subfolders = Directory.EnumerateDirectories(dir, "*", Options).Where(d => !IsDotName(d)).ToList();
        subfolders.Sort(NaturalComparer.Instance);
        foreach (string sub in subfolders) Collect(sub);
    }

    // Hidden the Unix way (.git, .thumbnails), which Windows doesn't mark as hidden.
    private static bool IsDotName(string path) => Path.GetFileName(path).StartsWith('.', StringComparison.Ordinal);

    private string Relative(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
}
