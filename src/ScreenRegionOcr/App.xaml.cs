using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Hardcodet.Wpf.TaskbarNotification;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;
using ScreenRegionOcr.Services.Capture;
using ScreenRegionOcr.Services.Configuration;
using ScreenRegionOcr.Services.Imaging;
using ScreenRegionOcr.Services.Input;
using ScreenRegionOcr.Services.Ocr;
using ScreenRegionOcr.Services.Platform;
using ScreenRegionOcr.Services.Selection;
using ScreenRegionOcr.Services.Text;
using ScreenRegionOcr.Services.Workflow;
using ScreenRegionOcr.UI;

namespace ScreenRegionOcr;

/// <summary>
/// Application composition root.
/// <para>
/// All services are wired here; every layer below this file talks only to
/// interfaces, so the OCR engine or the selection surface can be swapped without
/// touching anything else.
/// </para>
/// </summary>
public partial class App : Application
{
    private ISettingsService? _settingsService;
    private IOcrEngine? _ocrEngine;
    private IScreenCaptureService? _captureService;
    private IImagePreprocessor? _preprocessor;
    private ITextPostProcessor? _postProcessor;
    private IClipboardService? _clipboardService;
    private INotificationService? _notificationService;
    private IGlobalHotkeyService? _hotkeyService;
    private IRegionSelectionService? _selectionService;
    private OcrCaptureWorkflow? _workflow;

    private TextPreviewWindow? _previewWindow;
    private TaskbarIcon? _trayIcon;
    private bool _isCapturing;
    private bool _initialized;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Developer/CI smoke mode: runs OCR over a supplied image and exits without
        // creating tray UI. Example: ScreenRegionOcr.exe --ocr-file sample.png
        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--ocr-file", StringComparison.OrdinalIgnoreCase))
        {
            var exitCode = await RunCliOcrAsync(e.Args[1]);
            Shutdown(exitCode);
            return;
        }

        TryLoadTrayIcon();

        _ = InitializeAsync();
    }

    private static async Task<int> RunCliOcrAsync(string imagePath)
    {
        try
        {
            var engine = new TesseractOcrEngine();
            await engine.InitializeAsync();

            var bytes = await File.ReadAllBytesAsync(imagePath);
            var result = await engine.RecognizeAsync(
                bytes,
                new AppSettings().ToOcrOptions(),
                ScreenRegion.Empty);

            Console.WriteLine(result.Text);
            engine.Dispose();
            return result.Success ? 0 : 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private void TryLoadTrayIcon()
    {
        _trayIcon = Resources["TrayIcon"] as TaskbarIcon;
        if (_trayIcon is null) return;

        try
        {
            var streamInfo = GetResourceStream(new Uri(
                "pack://application:,,,/ScreenRegionOcr;component/Resources/tray-icon.png"));

            if (streamInfo?.Stream is null) return;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = streamInfo.Stream;
            bitmap.EndInit();
            bitmap.Freeze();

            _trayIcon.IconSource = bitmap;
        }
        catch (Exception)
        {
            // A missing icon must never prevent the application from starting.
        }
    }

    private async Task InitializeAsync()
    {
        if (_initialized) return;

        try
        {
            // ---------------------------------------------------------------------
            // Settings
            // ---------------------------------------------------------------------
            _settingsService = new JsonSettingsService();
            _settingsService.Load();

            // ---------------------------------------------------------------------
            // OCR engine (pretrained Tesseract models — no training in this project)
            // ---------------------------------------------------------------------
            _ocrEngine = new TesseractOcrEngine();
            await _ocrEngine.InitializeAsync();

            // ---------------------------------------------------------------------
            // Capture + preprocessing
            // ---------------------------------------------------------------------
            _captureService = new ScreenCaptureService();

            // The preprocessor reads the same setting the engine consumes.
            var preprocess = _settingsService.Current.PreprocessImage;
            var upscale = _settingsService.Current.UpscaleSmallImages;

            _preprocessor = new ImagePreprocessor(upscaleSmallImages: upscale);

            _postProcessor = new TextPostProcessor();
            _clipboardService = new WpfClipboardService();
            _notificationService = new TrayNotificationService(_trayIcon)
            {
                SoundEnabled = () => _settingsService!.Current.PlaySoundOnSuccess,
            };

            _selectionService = new WpfRegionSelectionService(_settingsService.Current.MinimumSelectionSize);

            _workflow = new OcrCaptureWorkflow(
                _captureService,
                _ocrEngine,
                _postProcessor,
                _preprocessor,
                _clipboardService);

            // ---------------------------------------------------------------------
            // Global hotkey
            // ---------------------------------------------------------------------
            _hotkeyService = new GlobalHotkeyService();
            _hotkeyService.HotkeyPressed += OnHotkeyPressed;

            RegisterHotkeyFromSettings();

            _initialized = true;

            _notificationService.Success(
                "Screen Region OCR is running",
                $"Press {_settingsService.Current.Hotkey} to capture text.");

            _ = _ocrEngine.AvailableLanguages.Count;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Screen Region OCR could not start:\n\n{ex.Message}",
                "Startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }

    private void RegisterHotkeyFromSettings()
    {
        if (_hotkeyService is null || _settingsService is null) return;

        var raw = _settingsService.Current.Hotkey;

        if (!HotkeyGesture.TryParse(raw, out var gesture))
        {
            // Fall back to the built-in default rather than leaving the app unusable.
            gesture = HotkeyGesture.Default;
        }

        if (!_hotkeyService.TryRegister(gesture))
        {
            _notificationService?.Error(
                "Hotkey unavailable",
                $"{gesture} is already in use by another application. " +
                "Change it in Settings.");
        }
    }

    private async void OnHotkeyPressed(object? sender, HotkeyGesture gesture)
    {
        if (_isCapturing || _captureService is null || _workflow is null || _settingsService is null)
            return;

        _isCapturing = true;

        try
        {
            await RunCaptureAsync();
        }
        catch (OperationCanceledException)
        {
            // User pressed Esc; not an error.
        }
        catch (Exception ex)
        {
            _notificationService?.Error("Capture failed", ex.Message);
        }
        finally
        {
            _isCapturing = false;
        }
    }

    private async Task RunCaptureAsync()
    {
        var settings = _settingsService!.Current;
        var capture = _captureService!;

        // Freeze a copy of the desktop first so the overlay never sees itself,
        // and so cancellation mid-drag cannot leave a half-captured bitmap.
        var origin = settings.CaptureVirtualScreen
            ? capture.GetVirtualScreenBounds()
            : capture.GetPrimaryScreenBounds();

        var background = await capture.CaptureRegionAsync(origin);

        var region = await _selectionService!.SelectRegionAsync(background, origin);
        if (region is null || region.Value.IsEmpty)
            return;

        // Crop the frozen snapshot instead of re-grabbing the screen, which avoids
        // capturing the overlay window and avoids a second flicker.
        var regionBytes = await capture.CropAsync(background, origin, region.Value);

        var options = settings.ToOcrOptions();

        var result = await _workflow!.RunAsync(
            regionBytes,
            region.Value,
            options,
            copyToClipboard: settings.AutoCopyToClipboard);

        PresentResult(result);
    }

    private void PresentResult(OcrWorkflowResult result)
    {
        var settings = _settingsService!.Current;

        if (!result.Recognition.Success)
        {
            _notificationService?.Error(
                "OCR failed",
                result.Recognition.ErrorMessage ?? "The OCR engine returned no result.");

            return;
        }

        if (!result.Recognition.HasText)
        {
            _notificationService?.Info(
                "No text found",
                "Nothing readable was detected in the selected region.");

            return;
        }

        if (settings.ShowPreviewWindow)
        {
            ShowPreview(result);
        }

        if (settings.AutoCopyToClipboard)
        {
            _notificationService?.Success(
                "Copied to clipboard",
                $"{result.FinalText.Length} characters from {result.Recognition.Region} in {result.TotalElapsed.TotalMilliseconds:0} ms.");
        }
        else
        {
            _notificationService?.Info(
                "Text extracted",
                $"{result.FinalText.Length} characters from {result.Recognition.Region}.");
        }
    }

    private void ShowPreview(OcrWorkflowResult result)
    {
        Dispatcher.Invoke(() =>
        {
            _previewWindow ??= new TextPreviewWindow();

            var payload = new OcrWorkflowPayload
            {
                StatusTitle = result.Recognition.Success ? "Extraction complete" : "Extraction failed",
                Details =
                    $"{result.Recognition.EngineName}  •  " +
                    $"{result.FinalText.Length} characters  •  " +
                    $"{result.TotalElapsed.TotalMilliseconds:0} ms  •  " +
                    $"{result.Recognition.MeanConfidence:0.0}% confidence",
                FinalText = result.FinalText,
                BadgeText = _settingsService!.Current.AutoCopyToClipboard ? "COPIED" : string.Empty,
            };

            _previewWindow.ShowResult(payload);

            _previewWindow.Show();
            _previewWindow.WindowState = WindowState.Normal;
            _previewWindow.Activate();
            _previewWindow.Focus();
        });
    }

    // -------------------------------------------------------------------------
    // Tray icon commands
    // -------------------------------------------------------------------------

    private void CaptureMenuItem_Click(object sender, RoutedEventArgs e)
    {
        OnHotkeyPressed(this, HotkeyGesture.Default);
    }

    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsService is null || _ocrEngine is null) return;

        var settings = _settingsService.Current;
        var window = new SettingsWindow(
            settings,
            _ocrEngine.AvailableLanguages,
            _ocrEngine.Name,
            string.Join(", ", _ocrEngine.AvailableLanguages));

        window.Owner = null;
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Topmost = true;

        if (window.ShowDialog() == true)
        {
            _settingsService.Save(window.GetResult());

            // Rebuild services that captured settings at construction time.
            _selectionService = new WpfRegionSelectionService(_settingsService.Current.MinimumSelectionSize);

            RegisterHotkeyFromSettings();
        }
    }

    private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var engine = _ocrEngine;

        var details =
            "Screen Region OCR\n\n" +
            "Captures a screen region, extracts text with a pretrained OCR engine, " +
            "and copies it to the clipboard.\n\n" +
            $"OCR engine: {engine?.Name ?? "unavailable"}\n" +
            $"Model directory: {TessDataLocator.Describe()}\n" +
            $"Hotkey: {_settingsService?.Current.Hotkey}\n\n" +
            "No OCR model is trained by this project — it only consumes the " +
            "pretrained model files shipped with the engine.";

        MessageBox.Show(details, "About Screen Region OCR", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Shutdown(0);
    }

    // -------------------------------------------------------------------------

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkeyService?.Dispose();
        _ocrEngine?.Dispose();

        _trayIcon?.Dispose();

        base.OnExit(e);
    }
}