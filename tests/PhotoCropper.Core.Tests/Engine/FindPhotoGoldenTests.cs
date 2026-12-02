using PhotoCropper.Core.Detection;
using PhotoCropper.Core.Export;
using PhotoCropper.Core.Models;
using PhotoCropper.TestHelpers;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace PhotoCropper.Core.Tests.Engine;

/// <summary>
/// Find Photo must keep finding the same boxes: a speed-up or clean-up that moves them is a change in behaviour.
/// Fixed-seed album scans (photos on a coloured page, a print on paper, a white-bordered print: every search Find
/// Photo makes) are clicked at each photo's centre with the others in place, as in the app, and the boxes found are
/// compared with <c>FindPhotoGolden.tsv</c>. When a change to the boxes is intended, run the tests once with
/// <c>PHOTOCROPPER_UPDATE_GOLDEN=1</c> to rewrite the file, and review its diff.
/// </summary>
public sealed class FindPhotoGoldenTests : IDisposable
{
    /// <summary>Allowed difference: the boxes are the same, give or take how OpenCV builds round on each platform.</summary>
    private const double PixelTolerance = 0.5;
    private const double AngleTolerance = 0.2;

    private readonly string _tempDir = TestImageFactory.CreateTempDirectory("FindPhotoGoldenTests");

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch (IOException) { }
    }

    [Fact]
    public void FindPhotoShouldKeepFindingTheSameBoxes()
    {
        string actual = FindAll();
        string goldenPath = GoldenPath();

        if (Environment.GetEnvironmentVariable("PHOTOCROPPER_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(goldenPath, actual);
            return;
        }

        var expected = Parse(File.ReadAllText(goldenPath));
        var found = Parse(actual);
        found.Keys.ShouldBe(expected.Keys, ignoreOrder: true);
        foreach (var (click, box) in expected)
        {
            var got = found[click];
            if (box == null || got == null)
            {
                got.ShouldBe(box, click);
                continue;
            }
            for (int i = 0; i < 4; i++)
            {
                Math.Abs(got[i] - box[i]).ShouldBeLessThanOrEqualTo(PixelTolerance, $"{click}: box moved ({Text(box)} -> {Text(got)})");
            }
            Math.Abs(got[4] - box[4]).ShouldBeLessThanOrEqualTo(AngleTolerance, $"{click}: box turned");
        }
    }

    private string FindAll()
    {
        var lines = new StringBuilder("# scan\tphoto\tcenterX\tcenterY\twidth\theight\tangle (see FindPhotoGoldenTests)\n");
        foreach (int seed in new[] { 1, 2, 3 })
        {
            Click(lines, $"page-{seed}", SampleScanFactory.CreateAlbumPage(Path.Combine(_tempDir, $"page-{seed}.png"), seed));
            Click(lines, $"paper-{seed}", SampleScanFactory.CreatePrintOnPaper(Path.Combine(_tempDir, $"paper-{seed}.png"), seed));
            Click(lines, $"bordered-{seed}", SampleScanFactory.CreateBorderedPrintScan(Path.Combine(_tempDir, $"bordered-{seed}.png"), seed));
        }
        return lines.ToString();
    }

    private static void Click(StringBuilder lines, string name, AlbumScan scan)
    {
        using var image = RestoreStage.ReadImage(scan.Path);
        var boxes = scan.Photos
            .Select(r => new RotatedBox(new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f), new SizeF(r.Width, r.Height), 0))
            .ToList();
        for (int i = 0; i < boxes.Count; i++)
        {
            var others = boxes.Where((_, j) => j != i).ToList();
            var found = PhotoAtPointLocator.Locate(image, boxes[i].Center, new DetectionOptions(), others);
            string box = found is { } f
                ? string.Create(CultureInfo.InvariantCulture, $"{f.Center.X:F2}\t{f.Center.Y:F2}\t{f.Size.Width:F2}\t{f.Size.Height:F2}\t{f.Angle:F2}")
                : "none";
            lines.Append(CultureInfo.InvariantCulture, $"{name}\t{i}\t{box}\n");
        }
    }

    /// <summary>Each click ("scan/photo") and the box found (centre, size, angle), or null when none was.</summary>
    private static Dictionary<string, double[]?> Parse(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#', StringComparison.Ordinal))
            .Select(line => line.Split('\t'))
            .ToDictionary(
                cells => $"{cells[0]}/{cells[1]}",
                cells => cells[2] == "none" ? null : cells[2..7].Select(c => double.Parse(c, CultureInfo.InvariantCulture)).ToArray());

    private static string Text(double[] box) => string.Join(", ", box.Select(v => v.ToString("F2", CultureInfo.InvariantCulture)));

    private static string GoldenPath([CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "FindPhotoGolden.tsv");
}
