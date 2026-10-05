using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Contract for a pretrained OCR engine.
/// <para>
/// This is the seam that allows the OCR engine to be swapped without touching any
/// other layer. Implementations consume a <em>pretrained</em> model supplied by a
/// third-party runtime; this project never trains or fine-tunes anything.
/// </para>
/// </summary>
public interface IOcrEngine : IDisposable
{
    /// <summary>Human-readable engine name, e.g. "Tesseract 5 (LSTM)".</summary>
    string Name { get; }

    /// <summary>True once <see cref="InitializeAsync"/> has completed successfully.</summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Language codes the engine can handle with the model files currently available on disk.
    /// </summary>
    IReadOnlyCollection<string> AvailableLanguages { get; }

    /// <summary>
    /// Loads native libraries and model weights. Safe to call more than once.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs recognition over an encoded image.
    /// </summary>
    /// <param name="imageBytes">
    /// PNG/JPEG/BMP encoded image bytes. Implementations should not mutate the array.
    /// </param>
    Task<OcrResult> RecognizeAsync(
        ReadOnlyMemory<byte> imageBytes,
        OcrOptions options,
        ScreenRegion region,
        CancellationToken cancellationToken = default);
}