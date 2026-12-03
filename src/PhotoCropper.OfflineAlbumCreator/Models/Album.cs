namespace PhotoCropper.OfflineAlbumCreator.Models;

/// <summary>An album: a folder holding images, with its photos' paths relative to the gallery root ('/'-separated).</summary>
/// <param name="Name">What the page calls it: the folder's own name ("Beach"), or the gallery title for the root.</param>
/// <param name="Path">The folder, relative to the root and '/'-separated ("Summer/Beach"); empty for the root. The page nests albums by it.</param>
/// <param name="Photos">Its photos, in the order the page shows them.</param>
public sealed record Album(string Name, string Path, IReadOnlyList<string> Photos);
