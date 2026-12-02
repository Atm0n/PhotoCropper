using PhotoCropper.Core.Workspace;
using PhotoCropper.Gui.Services;
using PhotoCropper.Gui.ViewModels;
using PhotoCropper.TestHelpers;

namespace PhotoCropper.Gui.Tests.ViewModels;

public sealed class ArchiveViewModelTests : IDisposable
{
    private readonly string _root;
    private readonly string _projects;
    private readonly string _archive;
    private readonly FakeHost _host;

    public ArchiveViewModelTests()
    {
        TestAppBuilder.EnsureInitialized();
        _root = TestImageFactory.CreateTempDirectory("ArchiveViewModelTests");
        _projects = Path.Combine(_root, "Projects");
        _archive = Path.Combine(_root, "Archive");
        Directory.CreateDirectory(_projects);
        Directory.CreateDirectory(_archive);
        _host = new FakeHost { ArchiveDirectory = _archive };
    }

    public void Dispose() => TestDirectory.TryDelete(_root);

    /// <summary>A project folder with <paramref name="photos"/> files in Final.</summary>
    private string MakeProject(string name, int photos)
    {
        string folder = Path.Combine(_projects, name);
        ProjectWorkspaceService.InitializeWorkspace(folder);
        for (int i = 1; i <= photos; i++)
        {
            File.WriteAllText(Path.Combine(ProjectWorkspaceService.GetFinalDirectory(folder), $"scan_0001_{i}.jpg"), $"{name} {i}");
        }
        return folder;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition not reached");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public void AddProjectsShouldListEachProjectOnceAndTickOnlyThoseWithPhotos()
    {
        string album = MakeProject("Album 1987", 3);
        string empty = MakeProject("Empty", 0);
        var vm = new ArchiveViewModel(_host);

        vm.AddProjects([album, empty, album + Path.DirectorySeparatorChar, Path.Combine(_root, "gone")], select: true);

        vm.Projects.Select(p => p.Name).ShouldBe(["Album 1987", "Empty"]);
        vm.Projects[0].PhotoCount.ShouldBe(3);
        vm.Projects[0].IsSelected.ShouldBeTrue();
        vm.Projects[1].IsSelected.ShouldBeFalse();
        vm.Projects[1].HasPhotos.ShouldBeFalse();
        vm.ArchiveDirectory.ShouldBe(_archive);
        vm.SendCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task SendShouldCopyEachProjectIntoAFolderNamedAfterIt()
    {
        string a = MakeProject("Album A", 2);
        string b = MakeProject("Album B", 1);
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a, b], select: true);
        vm.Projects[1].FolderName = "Holidays 1990";

        await vm.SendCommand.ExecuteAsync(null);

        Directory.GetFiles(Path.Combine(_archive, "Album A")).Length.ShouldBe(2);
        Directory.GetFiles(Path.Combine(_archive, "Holidays 1990")).Length.ShouldBe(1);
        _host.Records.Keys.ShouldBe([a, b], ignoreOrder: true);
        _host.Records[b].Destination.ShouldBe(Path.Combine(_archive, "Holidays 1990"));
        vm.Projects.ShouldAllBe(p => p.IsArchived && !p.StatusIsError);
        vm.LastTarget.ShouldBe(Path.Combine(_archive, "Holidays 1990"));
        vm.Summary.ShouldContain("2");
        vm.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task AnExistingFolderShouldBeUpdatedWhenTheUserSaysSo()
    {
        string a = MakeProject("Album A", 2);
        string target = Path.Combine(_archive, "Album A");
        Directory.CreateDirectory(target);
        await File.WriteAllTextAsync(Path.Combine(target, "mine.jpg"), "kept", TestContext.Current.CancellationToken);
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a], select: true);

        var send = vm.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.HasConflict);
        vm.ConflictProject.ShouldBe(vm.Projects[0]);
        vm.CanApplyToAll.ShouldBeFalse(); // only one project in this run
        vm.UpdateExistingCommand.Execute(null);
        await send;

        Directory.GetFiles(target).Length.ShouldBe(3);
        Directory.Exists(target + " (2)").ShouldBeFalse();
        vm.HasConflict.ShouldBeFalse();
    }

    [Fact]
    public async Task ApplyToAllShouldAnswerTheRemainingConflictsToo()
    {
        string a = MakeProject("Album A", 1);
        string b = MakeProject("Album B", 1);
        Directory.CreateDirectory(Path.Combine(_archive, "Album A"));
        Directory.CreateDirectory(Path.Combine(_archive, "Album B"));
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a, b], select: true);

        var send = vm.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.HasConflict);
        vm.CanApplyToAll.ShouldBeTrue();
        vm.ApplyToAll = true;
        vm.MakeNewFolderCommand.Execute(null);
        await send;

        Directory.GetFiles(Path.Combine(_archive, "Album A (2)")).Length.ShouldBe(1);
        Directory.GetFiles(Path.Combine(_archive, "Album B (2)")).Length.ShouldBe(1);
        Directory.GetFiles(Path.Combine(_archive, "Album A")).ShouldBeEmpty();
    }

    [Fact]
    public async Task SkipShouldLeaveTheProjectOutAndAskAgainForTheNext()
    {
        string a = MakeProject("Album A", 1);
        string b = MakeProject("Album B", 1);
        Directory.CreateDirectory(Path.Combine(_archive, "Album A"));
        Directory.CreateDirectory(Path.Combine(_archive, "Album B"));
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a, b], select: true);

        var send = vm.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.ConflictProject == vm.Projects[0]);
        vm.SkipProjectCommand.Execute(null);
        await WaitUntilAsync(() => vm.ConflictProject == vm.Projects[1]);
        vm.UpdateExistingCommand.Execute(null);
        await send;

        Directory.GetFiles(Path.Combine(_archive, "Album A")).ShouldBeEmpty();
        Directory.GetFiles(Path.Combine(_archive, "Album B")).Length.ShouldBe(1);
        _host.Records.Keys.ShouldBe([b]);
        vm.Projects[0].IsArchived.ShouldBeFalse();
    }

    [Fact]
    public async Task CancelWhileAskingShouldStopTheRun()
    {
        string a = MakeProject("Album A", 1);
        string b = MakeProject("Album B", 1);
        Directory.CreateDirectory(Path.Combine(_archive, "Album A"));
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a, b], select: true);

        var send = vm.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.HasConflict);
        vm.Cancel();
        await send;

        vm.IsRunning.ShouldBeFalse();
        vm.HasConflict.ShouldBeFalse();
        Directory.Exists(Path.Combine(_archive, "Album B")).ShouldBeFalse();
        _host.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task SendWithAMissingArchiveFolderShouldSaySo()
    {
        string a = MakeProject("Album A", 1);
        _host.ArchiveDirectory = Path.Combine(_root, "unplugged drive");
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a], select: true);

        await vm.SendCommand.ExecuteAsync(null);

        vm.HasError.ShouldBeTrue();
        _host.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnInvalidFolderNameShouldFailOnlyThatProject()
    {
        string a = MakeProject("Album A", 1);
        string b = MakeProject("Album B", 1);
        var vm = new ArchiveViewModel(_host);
        vm.AddProjects([a, b], select: true);
        vm.Projects[0].FolderName = "a/b";

        await vm.SendCommand.ExecuteAsync(null);

        vm.Projects[0].StatusIsError.ShouldBeTrue();
        vm.Projects[1].IsArchived.ShouldBeTrue();
        _host.Records.Keys.ShouldBe([b]);
    }

    [Fact]
    public void FindProjectsShouldListTheProjectsInAFolderOrTheFolderItself()
    {
        string b = MakeProject("B", 1);
        string a = MakeProject("A", 0);
        Directory.CreateDirectory(Path.Combine(_projects, "Not a project"));

        ArchiveViewModel.FindProjects(_projects).ShouldBe([a, b]);
        ArchiveViewModel.FindProjects(b).ShouldBe([b]);
        ArchiveViewModel.FindProjects(Path.Combine(_projects, "Not a project")).ShouldBeEmpty();
    }

    [Fact]
    public async Task AddFromFolderShouldTickTheProjectsNotArchivedYet()
    {
        string archived = MakeProject("Archived", 1);
        MakeProject("New", 1);
        MakeProject("No photos", 0);
        _host.Records[archived] = new ArchiveRecord { Destination = Path.Combine(_archive, "Archived"), ArchivedUtc = DateTime.UtcNow };
        _host.NextPickedFolder = _projects;
        var vm = new ArchiveViewModel(_host);

        await vm.AddFromFolderCommand.ExecuteAsync(null);

        vm.Projects.Select(p => (p.Name, p.IsSelected)).ShouldBe([("Archived", false), ("New", true), ("No photos", false)]);
        vm.Projects[0].IsArchived.ShouldBeTrue();

        vm.SelectAllCommand.Execute(null);
        vm.Projects.Select(p => p.IsSelected).ShouldBe([true, true, false]);
        vm.SelectNotArchivedCommand.Execute(null);
        vm.Projects.Select(p => p.IsSelected).ShouldBe([false, true, false]);
    }

    [Fact]
    public async Task AddFromAFolderWithoutProjectsShouldSaySo()
    {
        _host.NextPickedFolder = _archive;
        var vm = new ArchiveViewModel(_host);

        await vm.AddFromFolderCommand.ExecuteAsync(null);

        vm.Projects.ShouldBeEmpty();
        vm.HasError.ShouldBeTrue();
    }

    [Fact]
    public async Task ChooseArchiveShouldRememberTheFolder()
    {
        string other = Path.Combine(_root, "Other archive");
        Directory.CreateDirectory(other);
        _host.NextPickedFolder = other;
        var vm = new ArchiveViewModel(_host);

        await vm.ChooseArchiveCommand.ExecuteAsync(null);

        vm.ArchiveDirectory.ShouldBe(other);
        _host.ArchiveDirectory.ShouldBe(other);
    }

    private sealed class FakeHost : IArchiveHost
    {
        public string? NextPickedFolder { get; set; }
        public string? ArchiveDirectory { get; set; }
        public Dictionary<string, ArchiveRecord> Records { get; } = [];
        public List<string> Opened { get; } = [];

        public Task<string?> PickFolderAsync(string title) => Task.FromResult(NextPickedFolder);

        public void OpenFolder(string path) => Opened.Add(path);

        public ArchiveRecord? GetArchiveRecord(string projectFolder) =>
            Records.FirstOrDefault(kv => RecentProjects.SameFolder(kv.Key, projectFolder)).Value;

        public void RecordArchived(string projectFolder, ArchiveRecord record) => Records[projectFolder] = record;
    }
}
