namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Non-modal user feedback (toasts, sounds) that never blocks the capture pipeline.
/// </summary>
public interface INotificationService
{
    void Success(string title, string message);

    void Info(string title, string message);

    void Error(string title, string message);

    /// <summary>Plays the configured completion sound. Silently no-ops on failure.</summary>
    void PlaySuccessSound();
}