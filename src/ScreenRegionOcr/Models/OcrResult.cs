namespace ScreenRegionOcr.Models;

/// <summary>
/// Outcome of a single OCR request.
/// </summary>
public sealed record OcrResult
{
    public static OcrResult Empty { get; } = new();

    public string Text { get; init; } = string.Empty;

    public string EngineName { get; init; } = string.Empty;

    public double MeanConfidence { get; init; }

    public TimeSpan Duration { get; init; }

    public ScreenRegion Region { get; init; }

    public bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    public int CharacterCount => Text?.Length ?? 0;

    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public static OcrResult Failed(string engineName, string error, ScreenRegion region = default) => new()
    {
        Text = string.Empty,
        EngineName = engineName,
        Success = false,
        ErrorMessage = error,
        Region = region,
    };
}