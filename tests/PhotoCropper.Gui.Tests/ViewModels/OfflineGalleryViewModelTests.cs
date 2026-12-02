using PhotoCropper.Gui.ViewModels;
using PhotoCropper.OfflineAlbumCreator;
using PhotoCropper.OfflineAlbumCreator.Models;
using PhotoCropper.TestHelpers;

namespace PhotoCropper.Gui.Tests.ViewModels;

public sealed class OfflineGalleryViewModelTests : IDisposable
{
    private readonly string _root;
    private readonly string _folder;
    private readonly FakeHost _host = new();

    public OfflineGalleryViewModelTests()
    {
        TestAppBuilder.EnsureInitialized();
        _root = TestImageFactory.CreateTempDirectory("OfflineGalleryViewModelTests");
        _folder = Path.Combine(_root, "Family photos");
        Touch("loose.jpg");
        Touch("Summer/a.jpg");
        Touch("Summer/b.png");
        Touch("Summer/phone.heic");
    }

    [Fact]
    public async Task ChoosingAFolderShouldNameTheGalleryAfterItAndCountItsPhotos()
    {
        var vm = new OfflineGalleryViewModel(_host);
        vm.CreateCommand.CanExecute(null).ShouldBeFalse();
        _host.NextFolder = _folder;

        await vm.ChooseFolderCommand.ExecuteAsync(null);

        vm.Folder.ShouldBe(_folder);
        vm.Title.ShouldBe("Family photos");
        vm.Summary.ShouldContain("2");
        vm.Summary.ShouldContain("3");
        vm.Warning.ShouldContain("1");
        vm.CreateCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task ATypedTitleShouldBeKeptWhenAnotherFolderIsChosen()
    {
        var vm = new OfflineGalleryViewModel(_host);
        await vm.LoadFolderAsync(_folder);
        vm.Title = "Grandma's photos";

        await vm.LoadFolderAsync(Path.Combine(_folder, "Summer"));

        vm.Title.ShouldBe("Grandma's photos");
    }

    [Fact]
    public async Task ClearingTheTitleShouldLetTheNextFolderNameIt()
    {
        var vm = new OfflineGalleryViewModel(_host);
        await vm.LoadFolderAsync(_folder);
        vm.Title = "Grandma's photos";
        vm.Title = "";
        vm.CreateCommand.CanExecute(null).ShouldBeFalse("a gallery needs a title");

        await vm.LoadFolderAsync(Path.Combine(_folder, "Summer"));

        vm.Title.ShouldBe("Summer");
    }

    [Fact]
    public async Task AFolderWithoutPhotosShouldSaySoAndNotBeCreated()
    {
        string empty = Path.Combine(_root, "Empty");
        Directory.CreateDirectory(empty);
        var vm = new OfflineGalleryViewModel(_host);

        await vm.LoadFolderAsync(empty);

        vm.Summary.ShouldNotBeEmpty();
        vm.CreateCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateShouldWriteTheGalleryWithTheTitleAndOfferToOpenIt()
    {
        var vm = new OfflineGalleryViewModel(_host);
        await vm.LoadFolderAsync(_folder);
        vm.Title = "Grandma's photos";
        vm.OpenGalleryCommand.CanExecute(null).ShouldBeFalse();

        await vm.CreateCommand.ExecuteAsync(null);

        string gallery = Path.Combine(_folder, "gallery.html");
        vm.GalleryPath.ShouldBe(gallery);
        vm.HasResult.ShouldBeTrue();
        vm.ResultMessage.ShouldContain("gallery.html");
        vm.ErrorMessage.ShouldBeEmpty();
        (await File.ReadAllTextAsync(gallery, TestContext.Current.CancellationToken)).ShouldContain("Grandma\\u0027s photos");

        vm.OpenGalleryCommand.Execute(null);
        vm.OpenFolderCommand.Execute(null);
        _host.Opened.ShouldBe([gallery, _folder]);
    }

    [Fact]
    public async Task TheChosenLookShouldBeKeptWhenTheGalleryIsCreatedAgain()
    {
        var vm = new OfflineGalleryViewModel(_host);
        await vm.LoadFolderAsync(_folder);
        vm.IsClassicStyle.ShouldBeTrue("classic is the default look");

        vm.IsAlbumStyle = true;
        await vm.CreateCommand.ExecuteAsync(null);
        GalleryBuilder.ExistingStyle(_folder).ShouldBe(GalleryStyle.Album);

        var again = new OfflineGalleryViewModel(_host);
        await again.LoadFolderAsync(_folder);
        again.Style.ShouldBe(GalleryStyle.Album, "the folder's gallery already has that look");
        again.IsClassicStyle.ShouldBeFalse();
    }

    [Fact]
    public async Task AFolderThatIsGoneShouldShowAnError()
    {
        var vm = new OfflineGalleryViewModel(_host);

        await vm.LoadFolderAsync(Path.Combine(_root, "Missing"));

        vm.ErrorMessage.ShouldNotBeEmpty();
        vm.CreateCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task CancellingTheFolderPickerShouldChangeNothing()
    {
        var vm = new OfflineGalleryViewModel(_host);

        await vm.ChooseFolderCommand.ExecuteAsync(null);

        vm.HasFolder.ShouldBeFalse();
        vm.Title.ShouldBeEmpty();
    }

    public void Dispose() => TestDirectory.TryDelete(_root);

    private void Touch(string relativePath)
    {
        string path = Path.Combine(_folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    private sealed class FakeHost : IOfflineGalleryHost
    {
        public string? NextFolder { get; set; }
        public List<string> Opened { get; } = [];

        public Task<string?> PickFolderAsync(string title) => Task.FromResult(NextFolder);

        public void OpenPath(string path) => Opened.Add(path);
    }
}
