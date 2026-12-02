using PhotoCropper.Core.Export;
using PhotoCropper.Core.Extraction;
using PhotoCropper.Core.Models;

namespace PhotoCropper.Core.Tests.Export;

public class FileNameTemplateHelperTests
{
    [Fact]
    public void FormatFileNameDefaultPatternProducesOriginalAndIndex()
    {
        string result = FileNameTemplateHelper.FormatFileName(
            template: null,
            originalFileNameWithoutExt: "Scan001",
            photoIndex: 1,
            totalPhotos: 3,
            metadata: null,
            extension: ".jpg");

        result.ShouldBe("Scan001_1.jpg");
    }

    [Theory]
    [InlineData("scan_0001", 3, "Album 1987", PhotoStyle.BlackAndWhite, "Album 1987_1 BW_0001_003.jpg")]
    [InlineData("scan_0004", 1, "Album 1987", PhotoStyle.Sepia, "Album 1987_2 Sepia_0004_001.jpg")]
    // Faded colour prints are restored to colour, so they sort with colour.
    [InlineData("import_0012", 1, "Album 1987", PhotoStyle.FadedColor, "Album 1987_3 Colour_0012_001.jpg")]
    [InlineData("scan_0002", 2, "Album 1987", PhotoStyle.Color, "Album 1987_3 Colour_0002_002.jpg")]
    // A name without a number keeps the whole name.
    [InlineData("holiday", 2, "Trip", PhotoStyle.Color, "Trip_3 Colour_holiday_002.jpg")]
    // Unknown type and no project: the separators left over are cleaned up.
    [InlineData("scan_0001", 1, null, PhotoStyle.Unknown, "0001_001.jpg")]
    public void FormatFileNameProjectPatternNamesAfterProjectTypeScanAndPhoto(string original, int index, string? project, PhotoStyle style, string expected)
    {
        FileNameTemplateHelper.FormatFileName(
                FileNameTemplateHelper.ProjectPattern,
                new FileNameParts(original, index) { ProjectName = project, Style = style })
            .ShouldBe(expected);
    }

    [Fact]
    public void TypeLabelsShouldSortBlackAndWhiteThenSepiaThenColour()
    {
        string[] labels = [.. new[] { PhotoStyle.Color, PhotoStyle.Sepia, PhotoStyle.BlackAndWhite }.Select(FileNameTemplateHelper.TypeLabel)];

        labels.Order(StringComparer.OrdinalIgnoreCase).ShouldBe(["1 BW", "2 Sepia", "3 Colour"]);
    }

    [Fact]
    public void FormatFileNameZeroPaddedProducesPaddedIndex()
    {
        string result = FileNameTemplateHelper.FormatFileName(
            template: "{original}_{index:02}",
            originalFileNameWithoutExt: "FamilyAlbum",
            photoIndex: 5,
            totalPhotos: 12,
            metadata: null,
            extension: ".jpg");

        result.ShouldBe("FamilyAlbum_05.jpg");
    }

    [Fact]
    public void FormatFileNameThreeDigitPaddedProducesThreeDigitIndex()
    {
        string result = FileNameTemplateHelper.FormatFileName(
            template: "{original}_{index:000}",
            originalFileNameWithoutExt: "Doc",
            photoIndex: 7,
            totalPhotos: 50,
            metadata: null,
            extension: ".png");

        result.ShouldBe("Doc_007.png");
    }

    [Fact]
    public void FormatFileNameWithYearAndMetadataIncludesYear()
    {
        var metadata = new PhotoExportMetadata
        {
            Year = 1985
        };

        string result = FileNameTemplateHelper.FormatFileName(
            template: "{year}_{original}_{index:02}",
            originalFileNameWithoutExt: "Summer",
            photoIndex: 2,
            totalPhotos: 4,
            metadata: metadata,
            extension: ".jpg");

        result.ShouldBe("1985_Summer_02.jpg");
    }

    [Fact]
    public void FormatFileNameWithYearPatternButNoMetadataYearCleansLeadingSeparator()
    {
        var metadata = new PhotoExportMetadata(); // No year set

        string result = FileNameTemplateHelper.FormatFileName(
            template: "{year}_{original}_{index:02}",
            originalFileNameWithoutExt: "Summer",
            photoIndex: 2,
            totalPhotos: 4,
            metadata: metadata,
            extension: ".jpg");

        // Leading underscore should be cleanly removed
        result.ShouldBe("Summer_02.jpg");
    }

    [Fact]
    public void FormatFileNameWithDateTokenIncludesFormattedDate()
    {
        var metadata = new PhotoExportMetadata
        {
            DateTaken = new DateTime(1974, 8, 15)
        };

        string result = FileNameTemplateHelper.FormatFileName(
            template: "{date}_{index:02}",
            originalFileNameWithoutExt: "Trip",
            photoIndex: 1,
            totalPhotos: 2,
            metadata: metadata,
            extension: ".png");

        result.ShouldBe("1974-08-15_01.png");
    }

    [Fact]
    public void FormatFileNameSanitizesInvalidPathCharacters()
    {
        string result = FileNameTemplateHelper.FormatFileName(
            template: "{original}_photo:?*{index}",
            originalFileNameWithoutExt: "Test",
            photoIndex: 3,
            totalPhotos: 3,
            metadata: null,
            extension: ".jpg");

        result.ShouldNotContain(":");
        result.ShouldNotContain("?");
        result.ShouldNotContain("*");
        result.ShouldEndWith(".jpg");
    }

    [Fact]
    public void FormatFileNameTotalTokenReplacesTotalCount()
    {
        string result = FileNameTemplateHelper.FormatFileName(
            template: "{original}_photo_{index}_of_{total}",
            originalFileNameWithoutExt: "Batch1",
            photoIndex: 2,
            totalPhotos: 5,
            metadata: null,
            extension: ".jpg");

        result.ShouldBe("Batch1_photo_2_of_5.jpg");
    }

    [Fact]
    public void FormatPreviewGeneratesCleanPreview()
    {
        var meta = new PhotoExportMetadata { Year = 1990 };
        string preview = FileNameTemplateHelper.FormatPreview("{year}_{original}_{index:02}", sampleMetadata: meta);
        preview.ShouldBe("1990_Scan001_01.jpg");
    }
}
