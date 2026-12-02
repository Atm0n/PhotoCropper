namespace PhotoCropper.OfflineAlbumCreator.Models;

/// <summary>An album: a folder holding images, with its photos' paths relative to the gallery root ('/'-separated).</summary>
internal sealed record Album(string Name, IReadOnlyList<string> Photos);
