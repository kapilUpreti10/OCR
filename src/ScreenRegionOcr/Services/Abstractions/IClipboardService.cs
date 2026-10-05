namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Writes text to, and reads text from, the Windows clipboard.
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Places <paramref name="text"/> on the clipboard as Unicode text.
    /// Must be called from an STA thread.
    /// </summary>
    void SetText(string text);

    string? GetText();
}