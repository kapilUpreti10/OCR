using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;
using Tesseract;

namespace ScreenRegionOcr.Services.Ocr;

/// <summary>
/// OCR engine backed by the <b>pretrained</b> Tesseract 5 models shipped as
/// <c>*.traineddata</c> files. Nothing is trained here — the project only consumes
/// model weights published by the Tesseract project.
/// </summary>
/// <remarks>
/// This is the only class that references the Tesseract package. Replacing it with
/// another <see cref="IOcrEngine"/> implementation (ONNX Runtime, Windows AI,
/// a cloud API, …) requires no changes to the capture, clipboard or UI layers.
/// </remarks>
public sealed class TesseractOcrEngine : IOcrEngine
{
    private readonly string _tessDataDirectory;
    private readonly SemaphoreSlim _mutex = new(1, 1);
    private readonly ConcurrentDictionary<string, TesseractEngine> _engines = new();

    private bool _initialized;
    private bool _disposed;

    public string Name => "Tesseract 5";

    public bool IsInitialized => _initialized;

    public IReadOnlyCollection<string> AvailableLanguages { get; private set; } = Array.Empty<string>();

    /// <param name="tessDataDirectory">
    /// Folder holding the <c>*.traineddata</c> files. When null, <see cref="TessDataLocator"/>
    /// performs the lookup.
    /// </param>
    public TesseractOcrEngine(string? tessDataDirectory = null)
    {
        _tessDataDirectory = string.IsNullOrWhiteSpace(tessDataDirectory)
            ? TessDataLocator.Resolve()
            : tessDataDirectory;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized) return;

            if (!Directory.Exists(_tessDataDirectory))
                throw new DirectoryNotFoundException(
                    $"Tesseract model directory not found: '{_tessDataDirectory}'. " +
                    "Place eng.traineddata there — see README, section 'Model files'.");

            AvailableLanguages = TessDataLocator.DiscoverLanguages(_tessDataDirectory);

            if (AvailableLanguages.Count == 0)
                throw new FileNotFoundException(
                    $"No *.traineddata files in '{_tessDataDirectory}'. " +
                    "Download at least eng.traineddata to enable OCR.");

            _initialized = true;
        }
        finally
        {
            _mutex.Release();
        }
    }

    public async Task<OcrResult> RecognizeAsync(
        ReadOnlyMemory<byte> imageBytes,
        OcrOptions options,
        ScreenRegion region,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_initialized)
            throw new InvalidOperationException("Call InitializeAsync before RecognizeAsync.");

        if (imageBytes.IsEmpty)
            return OcrResult.Failed(Name, "Image data was empty.", region);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Tesseract engines are not thread safe, so recognition is serialised.
            await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var engine = GetOrCreateEngine(options);

                using var pix = Pix.LoadFromMemory(imageBytes.ToArray());
                using var page = engine.Process(pix, ToTessPageSegMode(options.PageSegMode));

                var text = page.GetText() ?? string.Empty;

                if (options.MinConfidence > 0)
                    text = FilterByConfidence(page, options.MinConfidence);

                var confidence = page.GetMeanConfidence();
                stopwatch.Stop();

                return new OcrResult
                {
                    Text = text,
                    EngineName = Name,
                    MeanConfidence = confidence,
                    Duration = stopwatch.Elapsed,
                    Region = region,
                    Success = true,
                };
            }
            finally
            {
                _mutex.Release();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return OcrResult.Failed(Name, ex.Message, region);
        }
    }

    private TesseractEngine GetOrCreateEngine(OcrOptions options)
    {
        var language = NormalizeLanguage(options.Language);
        var cacheKey = $"{language}|{options.EngineMode}";

        return _engines.GetOrAdd(cacheKey, _ =>
        {
            try
            {
                return new TesseractEngine(
                    _tessDataDirectory,
                    language,
                    ToTessEngineMode(options.EngineMode));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Could not load the Tesseract model for language '{language}' from " +
                    $"'{_tessDataDirectory}'. {ex.Message}",
                    ex);
            }
        });
    }

    /// <summary>
    /// Tesseract expects codes such as "eng" or "eng+hin". Unknown codes are dropped,
    /// and an empty result falls back to English.
    /// </summary>
    private string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return "eng";

        var available = AvailableLanguages;
        var requested = language
            .Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(code => code.ToLowerInvariant())
            .Where(available.Contains)
            .ToArray();

        return requested.Length == 0 ? "eng" : string.Join('+', requested);
    }

    private static Tesseract.PageSegMode ToTessPageSegMode(Models.PageSegMode mode) => mode switch
    {
        Models.PageSegMode.AutoOsd => Tesseract.PageSegMode.AutoOsd,
        Models.PageSegMode.SingleColumn => Tesseract.PageSegMode.SingleColumn,
        Models.PageSegMode.SingleBlock => Tesseract.PageSegMode.SingleBlock,
        Models.PageSegMode.SingleLine => Tesseract.PageSegMode.SingleLine,
        Models.PageSegMode.SingleWord => Tesseract.PageSegMode.SingleWord,
        Models.PageSegMode.SparseText => Tesseract.PageSegMode.SparseText,
        Models.PageSegMode.SparseTextOsd => Tesseract.PageSegMode.SparseTextOsd,
        Models.PageSegMode.RawLine => Tesseract.PageSegMode.RawLine,
        _ => Tesseract.PageSegMode.Auto,
    };

    private static Tesseract.EngineMode ToTessEngineMode(Models.EngineMode mode) => mode switch
    {
        Models.EngineMode.TesseractOnly => Tesseract.EngineMode.TesseractOnly,
        Models.EngineMode.LstmOnly => Tesseract.EngineMode.LstmOnly,
        Models.EngineMode.TesseractAndLstm => Tesseract.EngineMode.TesseractAndLstm,
        _ => Tesseract.EngineMode.Default,
    };

    /// <summary>
    /// Rebuilds the text from the recognised lines, keeping only those whose mean
    /// confidence meets <paramref name="minConfidence"/>. Runs inside the engine
    /// mutex because it reuses the page iterator.
    /// </summary>
    private static string FilterByConfidence(Page page, double minConfidence)
    {
        try
        {
            using var iterator = page.GetIterator();
            iterator.Begin();

            var kept = new List<string>();

            do
            {
                if (!iterator.IsAtBeginningOf(PageIteratorLevel.TextLine)) continue;

                var confidence = iterator.GetConfidence(PageIteratorLevel.TextLine);
                if (confidence < minConfidence) continue;

                var line = iterator.GetText(PageIteratorLevel.TextLine)?.Trim();
                if (!string.IsNullOrEmpty(line)) kept.Add(line);
            }
            while (iterator.Next(PageIteratorLevel.TextLine));

            return kept.Count > 0
                ? string.Join(Environment.NewLine, kept)
                : string.Empty;
        }
        catch
        {
            // Confidence filtering is a refinement; never fail a capture because of it.
            return string.Empty;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _mutex.Wait();
        try
        {
            foreach (var engine in _engines.Values)
                engine.Dispose();

            _engines.Clear();
            _initialized = false;
        }
        finally
        {
            _mutex.Release();
            _mutex.Dispose();
            _disposed = true;
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Diagnostic string used in logs and error messages.</summary>
    public override string ToString() =>
        $"{Name} (tessdata: {_tessDataDirectory}, languages: {string.Join(", ", AvailableLanguages)})";
}