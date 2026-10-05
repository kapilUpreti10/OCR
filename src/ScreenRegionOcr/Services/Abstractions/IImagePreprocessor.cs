namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Pixel-level preparation of a captured bitmap before it reaches the OCR engine:
/// grayscale conversion, contrast normalisation and upscaling of small regions.
/// </summary>
public interface IImagePreprocessor
{
    /// <summary>Returns preprocessed PNG bytes, or the input unchanged if nothing was needed.</summary>
    Task<byte[]> ProcessAsync(ReadOnlyMemory<byte> imageBytes, CancellationToken cancellationToken = default);
}