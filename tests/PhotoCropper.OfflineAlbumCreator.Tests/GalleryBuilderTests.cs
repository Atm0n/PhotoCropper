using System.Text.Json;
using PhotoCropper.OfflineAlbumCreator.Models;

namespace PhotoCropper.OfflineAlbumCreator.Tests;

public sealed class GalleryBuilderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"GalleryBuilderTests_{Guid.NewGuid():N}", "Family");

    public GalleryBuilderTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path.GetDirectoryName(_root)!, recursive: true);
        }
        catch (IOException)
        {
            // Still in use; the OS temp folder is cleaned up eventually.
        }
    }

    [Fact]
    public void BuildShouldMakeAnAlbumOfEveryFolderWithPhotosParentsFirst()
    {
        Touch("loose.jpg");
        Touch("Summer/a.jpg");
        Touch("Summer/Beach/b.png");
        Touch("Christmas/c.webp");
        Directory.CreateDirectory(Path.Combine(_root, "Empty"));

        var result = GalleryBuilder.Build(_root);

        result.AlbumCount.ShouldBe(4);
        result.PhotoCount.ShouldBe(4);
        result.OutputPath.ShouldBe(Path.Combine(_root, GalleryBuilder.DefaultFileName));
        var albums = ReadAlbums(result.OutputPath);
        albums.Select(a => a.Name).ShouldBe(["Family", "Christmas", "Summer", "Beach"]);
        albums.Select(a => a.Path).ShouldBe(["", "Christmas", "Summer", "Summer/Beach"]);
        albums[3].Photos.ShouldBe(["Summer/Beach/b.png"]);
    }

    [Fact]
    public void BuildShouldGiveAnAlbumUnderAFolderWithoutPhotosItsFullPath()
    {
        Touch("2024/Summer/a.jpg");

        var result = GalleryBuilder.Build(_root);

        var albums = ReadAlbums(result.OutputPath);
        albums.Count.ShouldBe(1);
        albums[0].Name.ShouldBe("Summer");
        albums[0].Path.ShouldBe("2024/Summer");
    }

    [Fact]
    public void BuildShouldUseTheGivenTitleForTheGalleryAndTheTopFolderAlbum()
    {
        Touch("loose.jpg");

        var result = GalleryBuilder.Build(_root, "Grandma's photos");

        using var data = ReadData(result.OutputPath);
        data.RootElement.GetProperty("title").GetString().ShouldBe("Grandma's photos");
        ReadAlbums(result.OutputPath)[0].Name.ShouldBe("Grandma's photos");
    }

    [Fact]
    public void BuildShouldSortNumbersInNamesAsPeopleDo()
    {
        Touch("img10.jpg");
        Touch("IMG1.jpg");
        Touch("img2.jpg");

        var result = GalleryBuilder.Build(_root);

        ReadAlbums(result.OutputPath)[0].Photos.ShouldBe(["IMG1.jpg", "img2.jpg", "img10.jpg"]);
    }

    [Fact]
    public void BuildShouldSkipDotFoldersAndReportPhotosBrowsersCantShow()
    {
        Touch(".thumbnails/t.jpg");
        Touch("Phone/a.jpg");
        Touch("Phone/b.HEIC");
        Touch("Phone/scan.tif");
        Touch("Phone/notes.txt");

        var result = GalleryBuilder.Build(_root);

        result.AlbumCount.ShouldBe(1);
        result.PhotoCount.ShouldBe(1);
        result.Unsupported.ShouldBe(["Phone/b.HEIC", "Phone/scan.tif"], ignoreOrder: true);
    }

    [Fact]
    public void BuildShouldKeepNamesFromBreakingOutOfThePageScript()
    {
        Touch("a.jpg");

        var result = GalleryBuilder.Build(_root, "</script><script>alert(1)</script>");

        string html = File.ReadAllText(result.OutputPath);
        html.Split("</script>").Length.ShouldBe(2, "only the page's own script may close");
        using var data = ReadData(result.OutputPath);
        data.RootElement.GetProperty("title").GetString().ShouldBe("</script><script>alert(1)</script>");
    }

    [Fact]
    public void BuildingAgainShouldReplaceThePageAndNotListIt()
    {
        Touch("a.jpg");
        GalleryBuilder.Build(_root);
        Touch("b.jpg");

        var result = GalleryBuilder.Build(_root);

        result.PhotoCount.ShouldBe(2);
        Directory.GetFiles(_root, "*.html").Length.ShouldBe(1);
    }

    [Fact]
    public void ScanShouldFindTheAlbumsWithoutWritingAnything()
    {
        Touch("a.jpg");
        Touch("Summer/b.jpg");
        Touch("Summer/c.heic");

        var content = GalleryBuilder.Scan(_root, "  Family photos  ");

        content.Title.ShouldBe("Family photos");
        content.Albums.Count.ShouldBe(2);
        content.PhotoCount.ShouldBe(2);
        content.Unsupported.ShouldBe(["Summer/c.heic"]);
        Directory.GetFiles(_root, "*.html").ShouldBeEmpty();
    }

    [Fact]
    public void WriteShouldShowChangesMadeToTheScannedContent()
    {
        Touch("Summer/b.jpg");
        var content = GalleryBuilder.Scan(_root);
        var renamed = content with { Albums = [content.Albums[0] with { Name = "Beach holidays" }] };

        var result = GalleryBuilder.Write(renamed);

        ReadAlbums(result.OutputPath)[0].Name.ShouldBe("Beach holidays");
    }

    [Fact]
    public void BuildShouldWriteTheClassicPageUnlessAnotherStyleIsChosen()
    {
        Touch("a.jpg");

        var classic = GalleryBuilder.Build(_root);
        GalleryBuilder.ExistingStyle(_root).ShouldBe(GalleryStyle.Classic);

        GalleryBuilder.Build(_root, style: GalleryStyle.Album);
        GalleryBuilder.ExistingStyle(_root).ShouldBe(GalleryStyle.Album);
        ReadAlbums(classic.OutputPath).Count.ShouldBe(1, "both styles carry the same album list");
    }

    [Theory]
    [InlineData(GalleryStyle.Classic)]
    [InlineData(GalleryStyle.Album)]
    public void EveryStyleShouldBeOneFileWithTheSharedPartsInIt(GalleryStyle style)
    {
        Touch("a.jpg");

        string html = File.ReadAllText(GalleryBuilder.Build(_root, style: style).OutputPath);

        html.ShouldNotContain("/*SHARED_CSS*/");
        html.ShouldNotContain("<!--VIEWER-->");
        html.ShouldNotContain("/*GALLERY_SCRIPT*/");
        html.ShouldContain("@media (max-width:899px)");
        html.ShouldContain("id=\"lb\"");
        html.ShouldContain("const LOOK = {");
        html.ShouldContain("function route()");
        html.IndexOf("const LOOK = {", StringComparison.Ordinal).ShouldBeLessThan(html.IndexOf("function route()", StringComparison.Ordinal));
    }

    [Fact]
    public void ExistingStyleShouldBeNullWithoutARecognisablePage()
    {
        GalleryBuilder.ExistingStyle(_root).ShouldBeNull("there is no page yet");

        File.WriteAllText(Path.Combine(_root, GalleryBuilder.DefaultFileName), "<html><head><title>Mine</title></head></html>");

        GalleryBuilder.ExistingStyle(_root).ShouldBeNull("a page of the user's own says no style");
    }

    [Fact]
    public void DefaultTitleShouldBeTheFolderName()
    {
        GalleryBuilder.DefaultTitle(_root + Path.DirectorySeparatorChar).ShouldBe("Family");
    }

    [Fact]
    public void BuildShouldRefuseAFolderThatDoesNotExist()
    {
        Should.Throw<DirectoryNotFoundException>(() => GalleryBuilder.Build(Path.Combine(_root, "missing")));
    }

    private void Touch(string relativePath)
    {
        string path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    /// <summary>The album list the page carries, as JSON after "const DATA = ".</summary>
    private static JsonDocument ReadData(string htmlPath)
    {
        const string marker = "const DATA = ";
        string html = File.ReadAllText(htmlPath);
        int start = html.IndexOf(marker, StringComparison.Ordinal);
        start.ShouldBeGreaterThan(0);
        start += marker.Length;
        int end = html.IndexOf(";\n", start, StringComparison.Ordinal);
        if (end < 0) end = html.IndexOf(";\r\n", start, StringComparison.Ordinal);
        return JsonDocument.Parse(html[start..end]);
    }

    private static List<(string Name, string Path, string[] Photos)> ReadAlbums(string htmlPath)
    {
        using var data = ReadData(htmlPath);
        return [.. data.RootElement.GetProperty("albums").EnumerateArray().Select(a => (
            a.GetProperty("name").GetString()!,
            a.GetProperty("path").GetString()!,
            a.GetProperty("photos").EnumerateArray().Select(p => p.GetString()!).ToArray()))];
    }
}
