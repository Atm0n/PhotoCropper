using PhotoCropper.Cli.Models;
using PhotoCropper.Cli.Services;

namespace PhotoCropper.Cli.Tests.Cli;

public sealed class GalleryProcessorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"GalleryProcessorTests_{Guid.NewGuid():N}");

    public GalleryProcessorTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Still in use; the OS temp folder is cleaned up eventually.
        }
    }

    [Fact]
    public void ExecuteShouldWriteTheGalleryIntoTheFolder()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Summer"));
        File.WriteAllBytes(Path.Combine(_root, "Summer", "a.jpg"), []);

        int exitCode = GalleryProcessor.Execute(new CliOptions { GalleryDirectory = _root, GalleryTitle = "Family" });

        exitCode.ShouldBe(0);
        File.Exists(Path.Combine(_root, "gallery.html")).ShouldBeTrue();
    }

    [Fact]
    public void ExecuteShouldFailForAFolderThatDoesNotExist()
    {
        int exitCode = GalleryProcessor.Execute(new CliOptions { GalleryDirectory = Path.Combine(_root, "missing") });

        exitCode.ShouldBe(1);
    }
}
