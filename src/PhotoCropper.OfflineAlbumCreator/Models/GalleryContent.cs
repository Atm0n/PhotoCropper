namespace PhotoCropper.OfflineAlbumCreator.Models;

/// <summary>
/// What a gallery shows, found by <see cref="GalleryBuilder.Scan"/>: it can be looked at (or changed, e.g. album names)
/// before <see cref="GalleryBuilder.Write"/> turns it into the page.
/// </summary>
/// <param name="Root">The folder the page is written into; photo paths are relative to it.</param>
/// <param name="Title">The gallery's title.</param>
/// <param name="Albums">Folders that hold photos, parents before their subfolders.</param>
/// <param name="Unsupported">Photos browsers can't show (HEIC, TIFF, RAW), left out; paths relative to the root.</param>
public sealed record GalleryContent(string Root, string Title, IReadOnlyList<Album> Albums, IReadOnlyList<string> Unsupported)
{
    /// <summary>Photos across every album.</summary>
    public int PhotoCount => Albums.Sum(a => a.Photos.Count);
}
