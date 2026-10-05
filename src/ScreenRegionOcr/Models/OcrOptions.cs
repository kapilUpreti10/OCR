namespace ScreenRegionOcr.Models;

/// <summary>
/// Options that influence a single OCR invocation.
/// </summary>
public sealed record OcrOptions
{
    public static OcrOptions Default { get; } = new();

    /// <summary>Tesseract language code(s), e.g. "eng" or "eng+hin".</summary>
    public string Language { get; init; } = "eng";

    /// <summary>Page segmentation mode. <see cref="PageSegMode.Auto"/> works well for screen regions.</summary>
    public PageSegMode PageSegMode { get; init; } = PageSegMode.Auto;

    /// <summary>Apply grayscale + contrast normalisation before recognition.</summary>
    public bool Preprocess { get; init; } = true;

    /// <summary>Suppress confidence values below this threshold (0-100). 0 disables filtering.</summary>
    public double MinConfidence { get; init; }

    public EngineMode EngineMode { get; init; } = EngineMode.Default;
}

/// <summary>
/// Mirror of <c>Tesseract.PageSegMode</c> so the abstractions layer does not
/// leak a dependency on the Tesseract package.
/// </summary>
public enum PageSegMode
{
    Auto = 0,
    AutoOsd = 1,
    SingleColumn = 2,
    SingleBlock = 3,
    SingleLine = 4,
    SingleWord = 5,
    SparseText = 7,
    SparseTextOsd = 8,
    RawLine = 9,
}

/// <summary>
/// Mirror of <c>Tesseract.EngineMode</c>.
/// </summary>
public enum EngineMode
{
    Default = 0,
    TesseractOnly = 1,
    LstmOnly = 2,
    TesseractAndLstm = 3,
}