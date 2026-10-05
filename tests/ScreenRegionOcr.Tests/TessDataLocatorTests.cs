using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Ocr;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class TessDataLocatorTests
{
    [Fact]
    public void DiscoverLanguages_reads_traineddata_files()
    {
        var directory = CreateTempDirectory("eng.traineddata", "fra.traineddata", "notes.txt");

        try
        {
            var languages = TessDataLocator.DiscoverLanguages(directory);

            Assert.Equal(2, languages.Count);
            Assert.Contains("eng", languages);
            Assert.Contains("fra", languages);
            Assert.DoesNotContain("notes", languages);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DiscoverLanguages_returns_empty_for_missing_directory()
    {
        var languages = TessDataLocator.DiscoverLanguages(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        Assert.Empty(languages);
    }

    [Fact]
    public void DiscoverLanguages_is_case_insensitive_on_extension()
    {
        var directory = CreateTempDirectory("ENG.TrainedData");

        try
        {
            var languages = TessDataLocator.DiscoverLanguages(directory);

            Assert.Contains("eng", languages);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory(params string[] fileNames)
    {
        var directory = Path.Combine(Path.GetTempPath(), "ScreenRegionOcrTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        foreach (var name in fileNames)
            File.WriteAllBytes(Path.Combine(directory, name), new byte[] { 0x00 });

        return directory;
    }
}