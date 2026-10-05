using System.Media;
using Hardcodet.Wpf.TaskbarNotification;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Platform;

/// <summary>
/// Feedback via the system tray balloon. Every call is guarded: losing a
/// notification must never abort an in-flight capture.
/// </summary>
public sealed class TrayNotificationService : INotificationService
{
    private readonly TaskbarIcon? _taskbarIcon;

    public TrayNotificationService(TaskbarIcon? taskbarIcon = null)
    {
        _taskbarIcon = taskbarIcon;
    }

    /// <summary>
    /// Honours the user's "play sound on success" preference. Read on each success so a
    /// settings change takes effect without recreating the service.
    /// </summary>
    public Func<bool> SoundEnabled { get; set; } = static () => true;

    public void Success(string title, string message)
    {
        Show(title, message, BalloonIcon.Info);

        if (SoundEnabled())
            PlaySuccessSound();
    }

    public void Info(string title, string message) =>
        Show(title, message, BalloonIcon.Info);

    public void Error(string title, string message) =>
        Show(title, message, BalloonIcon.Error);

    public void PlaySuccessSound()
    {
        try
        {
            SystemSounds.Asterisk.Play();
        }
        catch
        {
            // Audio is optional feedback; a missing device is not an error.
        }
    }

    private void Show(string title, string message, BalloonIcon icon)
    {
        if (_taskbarIcon is null) return;

        try
        {
            _taskbarIcon.ShowBalloonTip(title, message, icon);
        }
        catch
        {
            // Toast infrastructure can be unavailable (e.g. Explorer not running).
        }
    }
}