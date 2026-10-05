using System.Windows;
using System.Windows.Media;
using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.UI;

/// <summary>
/// Shows the recognised text and lets the user re-copy it, edit it, or save it.
/// </summary>
public sealed partial class TextPreviewWindow : Window
{
    public TextPreviewWindow()
    {
        InitializeComponent();
    }

    /// <summary>Post-processed text shown in the editor and returned by <see cref="GetResult"/>.</summary>
    public string Text => ResultTextBox.Text;

    public void ShowResult(OcrWorkflowPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        ResultTextBox.Text = payload.FinalText;
        ResultTextBox.CaretIndex = ResultTextBox.Text.Length;

        DetailsText.Text = payload.Details;
        StatusText.Text = payload.StatusTitle;

        BadgeText.Text = payload.BadgeText;
        BadgeText.Foreground = new SolidColorBrush(payload.BadgeForeground);
        BadgeBorder.Background = new SolidColorBrush(payload.BadgeBackground);
        BadgeText.Visibility = payload.BadgeText.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        CopyButton.IsEnabled = !string.IsNullOrEmpty(payload.FinalText);
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Text)) return;

        Clipboard.Clear();
        Clipboard.SetText(Text);
        Clipboard.Flush();

        StatusText.Text = "Copied to clipboard";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

/// <summary>Immutable snapshot fed into the preview window by the tray controller.</summary>
public sealed record OcrWorkflowPayload
{
    public required string StatusTitle { get; init; }

    public required string Details { get; init; }

    public required string FinalText { get; init; }

    public string BadgeText { get; init; } = string.Empty;

    public System.Windows.Media.Color BadgeForeground { get; init; } = System.Windows.Media.Colors.White;

    public System.Windows.Media.Color BadgeBackground { get; init; } = System.Windows.Media.Color.FromRgb(0x10, 0xB9, 0x81);
}