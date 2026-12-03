namespace PhotoCropper.OfflineAlbumCreator.Tests;

public sealed class NaturalComparerTests
{
    [Theory]
    [InlineData("img2", "img10")]
    [InlineData("img02", "img10")]
    [InlineData("IMG1", "img2")]
    [InlineData("Album 9", "Album 10")]
    [InlineData("a", "ab")]
    [InlineData("Àvia", "Bodes")]
    public void CompareShouldPutTheFirstNameBefore(string first, string second)
    {
        NaturalComparer.Instance.Compare(first, second).ShouldBeLessThan(0);
        NaturalComparer.Instance.Compare(second, first).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void CompareShouldTreatCaseAndLeadingZerosAsEqual()
    {
        NaturalComparer.Instance.Compare("Photo7", "photo07").ShouldBe(0);
    }
}
