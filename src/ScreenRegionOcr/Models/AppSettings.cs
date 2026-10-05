namespace ScreenRegionOcr.Models;

/// <summary>
/// User-editable application settings, persisted as JSON.
/// </summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "eng";

    /// <summary>Hotkey in the form "Ctrl+Shift+O".</summary>
    public string Hotkey { get; set; } = "Ctrl+Shift+O";

    /// <summary>Copy the extracted text to the clipboard automatically.</summary>
    public bool AutoCopyToClipboard { get; set; } = true;

    /// <summary>Show a window with the recognised text before/after copying.</summary>
    public bool ShowPreviewWindow { get; set; } = true;

    /// <summary>Play a system sound when text has been captured.</summary>
    public bool PlaySoundOnSuccess { get; set; } = true;

    /// <summary>Minimum selection width/height in pixels. Smaller selections are rejected.</summary>
    public int MinimumSelectionSize { get; set; } = 8;

    /// <summary>Scale small selections up before recognition (helps Tesseract on tiny fonts).</summary>
    public bool UpscaleSmallImages { get; set; } = true;

    /// <summary>Minimum confidence (0-100) below which characters are treated as noise.</summary>
    public double MinimumConfidence { get; set; }

    /// <summary>Enable grayscale/contrast normalisation before recognition.</summary>
    public bool PreprocessImage { get; set; } = true;

    /// <summary>Capture the whole virtual desktop rather than only the primary display.</summary>
    public bool CaptureVirtualScreen { get; set; } = true;

    public OcrOptions ToOcrOptions() => new()
    {
        Language = Language,
        PageSegMode = PageSegMode.Auto,
        Preprocess = PreprocessImage,
        MinConfidence = MinimumConfidence,
    };
}