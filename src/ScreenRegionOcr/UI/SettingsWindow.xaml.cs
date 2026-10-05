using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.UI;

/// <summary>
/// Settings dialog. Written without XAML data binding magic beyond simple
/// <c>Binding</c> tags, so the window stays readable and debuggable.
/// </summary>
public sealed partial class SettingsWindow : Window, INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private readonly IReadOnlyCollection<string> _availableLanguages;
    private readonly string _currentOcrStatus;
    private readonly string _currentOcrLanguages;

    /// <summary>Used only to drive the two bindings in <c>SettingsWindow.xaml</c>.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Notify(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public SettingsWindow(
        AppSettings settings,
        IReadOnlyCollection<string> availableLanguages,
        string ocrStatus,
        string ocrLanguages)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _availableLanguages = availableLanguages ?? Array.Empty<string>();
        _currentOcrStatus = ocrStatus;
        _currentOcrLanguages = ocrLanguages;

        InitializeComponent();
        DataContext = this;

        Loaded += OnLoaded;
    }

    public ObservableCollection<string> AvailableLanguages { get; } = new();

    /// <summary>
    /// Selected OCR language code. Named <c>SelectedLanguage</c> rather than
    /// <c>Language</c> so it does not shadow <see cref="FrameworkElement.Language"/>,
    /// which would otherwise hijack WPF's implicit <c>xml:lang</c> handling.
    /// </summary>
    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set { _selectedLanguage = value; Notify(nameof(SelectedLanguage)); }
    }

    private string _selectedLanguage = "eng";

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        foreach (var language in _availableLanguages.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            AvailableLanguages.Add(language);

        if (AvailableLanguages.Count == 0)
            AvailableLanguages.Add(_settings.Language);

        SelectedLanguage = AvailableLanguages.Contains(_settings.Language, StringComparer.OrdinalIgnoreCase)
            ? _settings.Language
            : AvailableLanguages[0];

        HotkeyBox.Text = _settings.Hotkey;
        AutoCopyBox.IsChecked = _settings.AutoCopyToClipboard;
        PreviewBox.IsChecked = _settings.ShowPreviewWindow;
        PreprocessBox.IsChecked = _settings.PreprocessImage;
        UpscaleBox.IsChecked = _settings.UpscaleSmallImages;
        VirtualScreenBox.IsChecked = _settings.CaptureVirtualScreen;
        SoundBox.IsChecked = _settings.PlaySoundOnSuccess;
        MinSizeSlider.Value = Math.Clamp(_settings.MinimumSelectionSize, MinSizeSlider.Minimum, MinSizeSlider.Maximum);
        UpdateMinSizeLabel();

        TessDataText.Text = $"{_currentOcrStatus}\nAvailable languages: {_currentOcrLanguages}";
        ValidateHotkey();
    }

    /// <summary>
    /// Applies the dialog's controls to a <em>copy</em> of the settings, so cancelling
    /// leaves the live configuration untouched.
    /// </summary>
    public AppSettings GetResult()
    {
        var result = Clone(_settings);

        result.Language = SelectedLanguage;
        result.Hotkey = HotkeyBox.Text?.Trim() ?? result.Hotkey;
        result.AutoCopyToClipboard = AutoCopyBox.IsChecked ?? true;
        result.ShowPreviewWindow = PreviewBox.IsChecked ?? true;
        result.PreprocessImage = PreprocessBox.IsChecked ?? true;
        result.UpscaleSmallImages = UpscaleBox.IsChecked ?? true;
        result.CaptureVirtualScreen = VirtualScreenBox.IsChecked ?? true;
        result.PlaySoundOnSuccess = SoundBox.IsChecked ?? true;
        result.MinimumSelectionSize = (int)MinSizeSlider.Value;

        return result;
    }

    private static AppSettings Clone(AppSettings source) => new()
    {
        Language = source.Language,
        Hotkey = source.Hotkey,
        AutoCopyToClipboard = source.AutoCopyToClipboard,
        ShowPreviewWindow = source.ShowPreviewWindow,
        PlaySoundOnSuccess = source.PlaySoundOnSuccess,
        MinimumSelectionSize = source.MinimumSelectionSize,
        UpscaleSmallImages = source.UpscaleSmallImages,
        MinimumConfidence = source.MinimumConfidence,
        PreprocessImage = source.PreprocessImage,
        CaptureVirtualScreen = source.CaptureVirtualScreen,
    };

    private void HotkeyBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        ValidateHotkey();
    }

    private void MinSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateMinSizeLabel();
    }

    private void UpdateMinSizeLabel()
    {
        if (MinSizeLabel is null) return;
        MinSizeLabel.Text = $"{(int)MinSizeSlider.Value}px";
    }

    private void ValidateHotkey()
    {
        if (HotkeyValidityText is null) return;

        var raw = HotkeyBox.Text;

        if (!HotkeyGesture.TryParse(raw, out var gesture))
        {
            HotkeyValidityText.Text = "Enter a shortcut such as Ctrl+Shift+O or Alt+F9.";
            HotkeyValidityText.Foreground = System.Windows.Media.Brushes.DarkRed;
            return;
        }

        HotkeyValidityText.Text = $"Will register as: {gesture}";
        HotkeyValidityText.Foreground = System.Windows.Media.Brushes.DarkGreen;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var raw = HotkeyBox.Text;

        if (!HotkeyGesture.TryParse(raw, out _))
        {
            MessageBox.Show(
                this,
                "The hotkey could not be parsed. Please use a format like Ctrl+Shift+O.",
                "Invalid hotkey",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
