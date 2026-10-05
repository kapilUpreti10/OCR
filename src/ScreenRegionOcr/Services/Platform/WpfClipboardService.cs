using System.Windows;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Platform;

/// <summary>
/// Clipboard access via the WPF <see cref="System.Windows.Clipboard"/> API.
/// Must be called on an STA thread; the retry loop absorbs the transient
/// <see cref="ExternalException"/> raised when another process holds the clipboard.
/// </summary>
public sealed class WpfClipboardService : IClipboardService
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(25);

    public void SetText(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));

        var attempts = 0;

        while (true)
        {
            try
            {
                Clipboard.Clear();

                // Empty text cannot be represented, so nothing is written.
                if (text.Length == 0) return;

                Clipboard.SetText(text, TextDataFormat.UnicodeText);

                // Push the data out of this process immediately so it survives
                // even if the app is closed straight after a capture.
                Clipboard.Flush();
                return;
            }
            catch (System.Runtime.InteropServices.ExternalException) when (attempts < MaxAttempts)
            {
                attempts++;
                Thread.Sleep(RetryDelay);
            }
        }
    }

    public string? GetText()
    {
        var attempts = 0;

        while (true)
        {
            try
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : null;
            }
            catch (System.Runtime.InteropServices.ExternalException) when (attempts < MaxAttempts)
            {
                attempts++;
                Thread.Sleep(RetryDelay);
            }
        }
    }
}