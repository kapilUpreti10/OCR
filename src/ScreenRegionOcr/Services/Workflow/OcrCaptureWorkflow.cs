using System.Diagnostics;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Workflow;

/// <summary>
/// Result of a full capture-and-recognise run.
/// </summary>
public sealed class OcrWorkflowResult
{
    public required OcrResult Recognition { get; init; }

    /// <summary>Text after post-processing — what is placed on the clipboard.</summary>
    public required string FinalText { get; init; }

    public required TimeSpan TotalElapsed { get; init; }

    public bool Success => Recognition.Success && Recognition.HasText;
}

/// <summary>
/// Orchestrates the end-to-end pipeline:
/// capture → (optional) preprocess → OCR → post-process → clipboard.
/// <para>
/// Deliberately free of UI types so the workflow can be unit tested and reused by
/// a future headless host (CLI, service, tray-only shell, …).
/// </para>
/// </summary>
public sealed class OcrCaptureWorkflow
{
    private readonly IScreenCaptureService _captureService;
    private readonly IOcrEngine _ocrEngine;
    private readonly ITextPostProcessor _postProcessor;
    private readonly IImagePreprocessor? _preprocessor;
    private readonly IClipboardService? _clipboardService;

    public OcrCaptureWorkflow(
        IScreenCaptureService captureService,
        IOcrEngine ocrEngine,
        ITextPostProcessor postProcessor,
        IImagePreprocessor? preprocessor = null,
        IClipboardService? clipboardService = null)
    {
        _captureService = captureService ?? throw new ArgumentNullException(nameof(captureService));
        _ocrEngine = ocrEngine ?? throw new ArgumentNullException(nameof(ocrEngine));
        _postProcessor = postProcessor ?? throw new ArgumentNullException(nameof(postProcessor));
        _preprocessor = preprocessor;
        _clipboardService = clipboardService;
    }

    /// <summary>
    /// Runs the pipeline over an existing image.
    /// </summary>
    /// <param name="copyToClipboard">When true, the post-processed text is written to the clipboard.</param>
    public async Task<OcrWorkflowResult> RunAsync(
        byte[] imageBytes,
        ScreenRegion region,
        OcrOptions options,
        bool copyToClipboard,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        ArgumentNullException.ThrowIfNull(options);

        var started = Stopwatch.StartNew();

        var prepared = imageBytes;

        if (options.Preprocess && _preprocessor is not null)
            prepared = await _preprocessor.ProcessAsync(imageBytes, cancellationToken).ConfigureAwait(false);

        var recognition = await _ocrEngine
            .RecognizeAsync(prepared, options, region, cancellationToken)
            .ConfigureAwait(false);

        var finalText = _postProcessor.Process(recognition.Text);

        if (copyToClipboard && _clipboardService is not null && !string.IsNullOrEmpty(finalText))
            _clipboardService.SetText(finalText);

        started.Stop();

        return new OcrWorkflowResult
        {
            Recognition = recognition,
            FinalText = finalText,
            TotalElapsed = started.Elapsed,
        };
    }
}