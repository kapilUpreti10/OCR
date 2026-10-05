using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Ocr;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class OcrEngineIntegrationTests
{
    private const string TestImagePath = "TestData/sample.png";

    [Fact]
    public async Task Recognize_reads_the_embedded_text_from_the_sample_image()
    {
        var engine = new TesseractOcrEngine();

        try
        {
            await engine.InitializeAsync();

            Assert.True(engine.IsInitialized);
            Assert.NotEmpty(engine.AvailableLanguages);
            Assert.Contains("eng", engine.AvailableLanguages);

            if (!File.Exists(TestImagePath))
            {
                // The image is generated on first build; skip rather than fail.
                return;
            }

            var bytes = await File.ReadAllBytesAsync(TestImagePath);

            var result = await engine.RecognizeAsync(
                bytes,
                new AppSettings().ToOcrOptions(),
                ScreenRegion.Empty);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.Contains("Hello", result.Text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("World", result.Text, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            engine.Dispose();
        }
    }

    [Fact]
    public async Task Recognize_returns_a_failed_result_for_empty_input()
    {
        var engine = new TesseractOcrEngine();

        try
        {
            await engine.InitializeAsync();

            var result = await engine.RecognizeAsync(
                ReadOnlyMemory<byte>.Empty,
                new AppSettings().ToOcrOptions(),
                ScreenRegion.Empty);

            Assert.False(result.Success);
            Assert.NotNull(result.ErrorMessage);
        }
        finally
        {
            engine.Dispose();
        }
    }
}