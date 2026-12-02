using PhotoCropper.Core.Extraction;
using PhotoCropper.Core.Models;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PhotoCropper.Core.Export;

/// <summary>What a file name is made from: the photo's source name and number, and what is known about it.</summary>
/// <param name="Original">The scan's (or imported photo's) file name without extension, for {original} and {scan}.</param>
/// <param name="Index">The photo's number within its scan, for {index}.</param>
public sealed record FileNameParts(string Original, int Index)
{
    /// <summary>How many photos the scan has, for {total}.</summary>
    public int Total { get; init; } = 1;

    /// <summary>For {year} and {date}.</summary>
    public PhotoExportMetadata? Metadata { get; init; }

    /// <summary>For {project}; empty when null.</summary>
    public string? ProjectName { get; init; }

    /// <summary>For {type}; empty when unknown.</summary>
    public PhotoStyle Style { get; init; }
}

public static partial class FileNameTemplateHelper
{
    public const string DefaultPattern = "{original}_{index}";

    /// <summary>
    /// The default for project photos: "Album 1987_1 BW_0001_003.jpg". Names stay unique across projects, so
    /// finished photos from several projects can share a folder, and sorted by name they come black and white first,
    /// then sepia, then colour.
    /// </summary>
    public const string ProjectPattern = "{project}_{type}_{scan}_{index:03}";
    public const string ZeroPaddedPattern = "{original}_{index:02}";
    public const string YearOriginalPattern = "{year}_{original}_{index:02}";
    public const string YearIndexPattern = "{year}_{index:02}";
    public const string PhotoPrefixPattern = "{original}_photo_{index}";

    public static readonly IReadOnlyList<string> Presets = [
        ProjectPattern,
        DefaultPattern,
        ZeroPaddedPattern,
        YearOriginalPattern,
        YearIndexPattern,
        PhotoPrefixPattern
    ];

    private static readonly char[] CrossPlatformInvalidFileNameChars =
    [
        '\\', '/', ':', '*', '?', '"', '<', '>', '|'
    ];

    [GeneratedRegex(@"^[\W_]+|[\W_]+$")]
    private static partial Regex SeparatorTrimRegex();

    [GeneratedRegex(@"([_\-\s]){2,}")]
    private static partial Regex DuplicateSeparatorRegex();

    [GeneratedRegex(@"(\d+)$")]
    private static partial Regex TrailingNumberRegex();

    /// <summary>The number a scan or import name ends with ("scan_0003" → "0003"); the whole name when it has none.</summary>
    public static string ScanNumber(string originalFileNameWithoutExt)
    {
        ArgumentNullException.ThrowIfNull(originalFileNameWithoutExt);
        var match = TrailingNumberRegex().Match(originalFileNameWithoutExt);
        return match.Success ? match.Groups[1].Value : originalFileNameWithoutExt;
    }

    /// <summary>
    /// The {type} text: a number that sorts the groups (black and white, sepia, colour) and a word for people. Faded
    /// colour prints are restored to colour, so they go with colour. Empty when the type isn't known.
    /// </summary>
    public static string TypeLabel(PhotoStyle style) => style switch
    {
        PhotoStyle.BlackAndWhite => "1 BW",
        PhotoStyle.Sepia => "2 Sepia",
        PhotoStyle.FadedColor or PhotoStyle.Color => "3 Colour",
        _ => string.Empty
    };

    /// <summary>True when names under <paramref name="template"/> depend on the photo's type.</summary>
    public static bool UsesType(string? template) =>
        template?.Contains("{type}", StringComparison.OrdinalIgnoreCase) == true;

    public static string FormatFileName(
        string? template,
        string originalFileNameWithoutExt,
        int photoIndex,
        int totalPhotos = 1,
        PhotoExportMetadata? metadata = null,
        string extension = ".jpg") =>
        FormatFileName(template, new FileNameParts(originalFileNameWithoutExt, photoIndex) { Total = totalPhotos, Metadata = metadata }, extension);

    public static string FormatFileName(string? template, FileNameParts parts, string extension = ".jpg")
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(parts.Original);
        ArgumentNullException.ThrowIfNull(extension);
        string originalFileNameWithoutExt = parts.Original;
        int photoIndex = parts.Index;
        int totalPhotos = parts.Total;
        var metadata = parts.Metadata;

        string effectiveTemplate = string.IsNullOrWhiteSpace(template) ? DefaultPattern : template.Trim();

        // Ensure extension starts with dot
        string cleanExt = extension is ['.', ..] ? extension : $".{extension}";

        string result = effectiveTemplate;

        // Replace original/filename
        result = result.Replace("{original}", originalFileNameWithoutExt, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{filename}", originalFileNameWithoutExt, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{scan}", ScanNumber(originalFileNameWithoutExt), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{project}", parts.ProjectName?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{type}", TypeLabel(parts.Style), StringComparison.OrdinalIgnoreCase);

        // Replace total
        result = result.Replace("{total}", totalPhotos.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{total:02}", totalPhotos.ToString("D2", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{total:D2}", totalPhotos.ToString("D2", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

        // Replace index formats
        result = result.Replace("{index:03}", photoIndex.ToString("D3", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index:000}", photoIndex.ToString("D3", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index:D3}", photoIndex.ToString("D3", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index:02}", photoIndex.ToString("D2", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index:00}", photoIndex.ToString("D2", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index:D2}", photoIndex.ToString("D2", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{index}", photoIndex.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

        // Replace metadata tokens
        string yearStr = metadata?.Year?.ToString(CultureInfo.InvariantCulture) ?? "";
        string dateStr = metadata?.FormattedDate("yyyy-MM-dd") ?? (metadata?.Year?.ToString(CultureInfo.InvariantCulture) ?? "");

        result = result.Replace("{year}", yearStr, StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{date}", dateStr, StringComparison.OrdinalIgnoreCase);

        // Sanitize invalid characters
        char[] invalidChars = Path.GetInvalidFileNameChars();
        char[] resultChars = result.ToCharArray();
        for (int i = 0; i < resultChars.Length; i++)
        {
            if (Array.IndexOf(invalidChars, resultChars[i]) >= 0 ||
                Array.IndexOf(CrossPlatformInvalidFileNameChars, resultChars[i]) >= 0)
            {
                resultChars[i] = '_';
            }
        }
        result = new string(resultChars);

        // Clean up duplicate separators and leading/trailing separators if year/date was empty
        result = DuplicateSeparatorRegex().Replace(result, "$1");
        result = result.Trim();
        if (result is ['_' or '-', ..])
        {
            result = result.TrimStart('_', '-');
        }
        if (result is [.., '_' or '-'])
        {
            result = result.TrimEnd('_', '-');
        }

        // If after replacements result is empty, fallback to default
        if (string.IsNullOrWhiteSpace(result))
        {
            result = $"{originalFileNameWithoutExt}_{photoIndex}";
        }

        // If template already contained extension, don't duplicate
        if (result.EndsWith(cleanExt, StringComparison.OrdinalIgnoreCase))
        {
            return result;
        }

        return $"{result}{cleanExt}";
    }

    public static string FormatPreview(
        string? template,
        string sampleOriginalName = "Scan001",
        int sampleIndex = 1,
        int sampleTotal = 4,
        PhotoExportMetadata? sampleMetadata = null,
        string extension = ".jpg") =>
        FormatPreview(
            template,
            new FileNameParts(sampleOriginalName, sampleIndex) { Total = sampleTotal, Metadata = sampleMetadata, ProjectName = "Album", Style = PhotoStyle.BlackAndWhite },
            extension);

    /// <summary>A sample name for showing what a pattern gives.</summary>
    public static string FormatPreview(string? template, FileNameParts sample, string extension = ".jpg") =>
        FormatFileName(template, sample, extension);
}
