namespace PhotoCropper.OfflineAlbumCreator.Models;

/// <summary>An album: a folder holding images, with its photos' paths relative to the gallery root ('/'-separated).</summary>
/// <param name="Name">What the page calls it: the folder's path from the root ("Summer / Beach"), or the gallery title for the root.</param>
/// <param name="Photos">Its photos, in the order the page shows them.</param>
public sealed record Album(string Name, IReadOnlyList<string> Photos);
