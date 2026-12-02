using PhotoCropper.Core.Workspace;
using PhotoCropper.TestHelpers;

namespace PhotoCropper.Core.Tests.Workspace;

public sealed class ProjectArchiveServiceTests : IDisposable
{
    private readonly string _root = TestImageFactory.CreateTempDirectory("ProjectArchiveServiceTests");
    private readonly string _project;
    private readonly string _archive;

    public ProjectArchiveServiceTests()
    {
        _project = Path.Combine(_root, "Album 1987");
        _archive = Path.Combine(_root, "Archive");
        ProjectWorkspaceService.InitializeWorkspace(_project);
        Directory.CreateDirectory(_archive);
    }

    public void Dispose() => TestDirectory.TryDelete(_root);

    private string AddFinal(string name, string content = "photo")
    {
        string path = Path.Combine(ProjectWorkspaceService.GetFinalDirectory(_project), name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void PlanShouldNameTheFolderAfterTheProject()
    {
        AddFinal("scan_0001_1.jpg");

        var plan = ProjectArchiveService.Plan(_project + Path.DirectorySeparatorChar, _archive);

        plan.FolderName.ShouldBe("Album 1987");
        plan.TargetDirectory.ShouldBe(Path.Combine(_archive, "Album 1987"));
        plan.TargetExists.ShouldBeFalse();
        plan.Files.Select(Path.GetFileName).ShouldBe(["scan_0001_1.jpg"]);
    }

    [Fact]
    public void PlanShouldLeaveOutHiddenAndTemporaryFiles()
    {
        AddFinal("b.jpg");
        AddFinal("a.jpg");
        AddFinal("c.jpg.tmp");
        AddFinal(".hidden");
        if (OperatingSystem.IsWindows())
        {
            // Only Windows has a hidden attribute; elsewhere a leading dot is what hides a file.
            File.SetAttributes(AddFinal("thumbs.db"), FileAttributes.Hidden);
        }

        var plan = ProjectArchiveService.Plan(_project, _archive);

        plan.Files.Select(Path.GetFileName).ShouldBe(["a.jpg", "b.jpg"]);
    }

    [Fact]
    public void PlanShouldFindNothingWhenFinalIsEmptyOrMissing()
    {
        ProjectArchiveService.Plan(_project, _archive).Files.ShouldBeEmpty();

        Directory.Delete(ProjectWorkspaceService.GetFinalDirectory(_project));
        ProjectArchiveService.Plan(_project, _archive).Files.ShouldBeEmpty();
    }

    [Fact]
    public void PlanShouldCountPhotosThatWereNotExported()
    {
        var session = WorkspaceSessionState.CreateNew();
        session.Photos.Add(new ProjectPhoto { Id = "scan_0001_p01", Number = 1 });
        session.Photos.Add(new ProjectPhoto { Id = "scan_0001_p02", Number = 2 });
        ProjectWorkspaceService.SaveSession(_project, session);
        string sessionBefore = File.ReadAllText(ProjectWorkspaceService.GetSessionFilePath(_project));

        var plan = ProjectArchiveService.Plan(_project, _archive);

        plan.StalePhotoCount.ShouldBe(2);
        // Planning only reads the project.
        File.ReadAllText(ProjectWorkspaceService.GetSessionFilePath(_project)).ShouldBe(sessionBefore);
    }

    [Fact]
    public void PlanShouldRefuseAnArchiveInsideTheProject()
    {
        Should.Throw<ArgumentException>(() => ProjectArchiveService.Plan(_project, ProjectWorkspaceService.GetFinalDirectory(_project)));
        Should.Throw<ArgumentException>(() => ProjectArchiveService.Plan(_project, _project));
        ProjectArchiveService.IsInsideProject(_project, _project + " copy").ShouldBeFalse();
    }

    [Theory]
    [InlineData("Album 1987", true)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("a/b", false)]
    [InlineData("..", false)]
    [InlineData(" padded ", false)]
    public void IsValidFolderNameShouldAcceptOnlyASingleFolderName(string name, bool valid) =>
        ProjectArchiveService.IsValidFolderName(name).ShouldBe(valid);

    [Fact]
    public void CopyShouldCopyTheFinalPhotosIntoANewFolder()
    {
        AddFinal("a.jpg", "A");
        AddFinal("b.jpg", "B");

        var result = ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.Update, cancellationToken: TestContext.Current.CancellationToken);

        result.TargetDirectory.ShouldBe(Path.Combine(_archive, "Album 1987"));
        result.Copied.ShouldBe(2);
        result.Failed.ShouldBe(0);
        File.ReadAllText(Path.Combine(result.TargetDirectory, "a.jpg")).ShouldBe("A");
        File.ReadAllText(Path.Combine(result.TargetDirectory, "b.jpg")).ShouldBe("B");
        Directory.GetFiles(result.TargetDirectory).Length.ShouldBe(2);
        // The project keeps its photos.
        File.Exists(Path.Combine(ProjectWorkspaceService.GetFinalDirectory(_project), "a.jpg")).ShouldBeTrue();
    }

    [Fact]
    public void UpdateShouldCopyOnlyChangedFilesAndKeepTheOthers()
    {
        AddFinal("a.jpg", "A");
        string b = AddFinal("b.jpg", "B");
        ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.Update, cancellationToken: TestContext.Current.CancellationToken);
        string target = Path.Combine(_archive, "Album 1987");
        File.WriteAllText(Path.Combine(target, "kept.jpg"), "mine");

        File.WriteAllText(b, "B, restored again");
        File.SetLastWriteTimeUtc(b, DateTime.UtcNow.AddMinutes(1));
        AddFinal("c.jpg", "C");
        var plan = ProjectArchiveService.Plan(_project, _archive);
        plan.TargetExists.ShouldBeTrue();
        var result = ProjectArchiveService.Copy(plan, ArchiveConflictMode.Update, cancellationToken: TestContext.Current.CancellationToken);

        result.TargetDirectory.ShouldBe(target);
        result.Copied.ShouldBe(2);
        result.Unchanged.ShouldBe(1);
        File.ReadAllText(Path.Combine(target, "b.jpg")).ShouldBe("B, restored again");
        File.ReadAllText(Path.Combine(target, "kept.jpg")).ShouldBe("mine");
        Directory.GetFiles(target, "*.tmp").ShouldBeEmpty();
    }

    [Fact]
    public void NewFolderShouldLeaveTheExistingFolderAlone()
    {
        AddFinal("a.jpg", "A");
        ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.Update, cancellationToken: TestContext.Current.CancellationToken);

        var second = ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.NewFolder, cancellationToken: TestContext.Current.CancellationToken);
        var third = ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.NewFolder, cancellationToken: TestContext.Current.CancellationToken);

        second.TargetDirectory.ShouldBe(Path.Combine(_archive, "Album 1987 (2)"));
        third.TargetDirectory.ShouldBe(Path.Combine(_archive, "Album 1987 (3)"));
        File.Exists(Path.Combine(second.TargetDirectory, "a.jpg")).ShouldBeTrue();
    }

    [Fact]
    public void CopyShouldReportProgressAndStopWhenCancelled()
    {
        AddFinal("a.jpg");
        AddFinal("b.jpg");
        var reported = new List<int>();
        using var cts = new CancellationTokenSource();
        var progress = new SyncProgress(done =>
        {
            reported.Add(done);
            cts.Cancel();
        });

        Should.Throw<OperationCanceledException>(() =>
            ProjectArchiveService.Copy(ProjectArchiveService.Plan(_project, _archive), ArchiveConflictMode.Update, progress, cts.Token));

        reported.ShouldBe([1]);
    }

    private sealed class SyncProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
