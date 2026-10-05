using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Post-processing applied to raw OCR output before it reaches the clipboard.
/// </summary>
public interface ITextPostProcessor
{
    string Process(string rawText);
}