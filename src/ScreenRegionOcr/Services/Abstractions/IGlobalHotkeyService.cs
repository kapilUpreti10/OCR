using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Registers a system-wide keyboard shortcut that fires even when the application
/// is not focused.
/// </summary>
public interface IGlobalHotkeyService : IDisposable
{
    /// <summary>Raised on the UI thread when the registered hotkey is pressed.</summary>
    event EventHandler<HotkeyGesture>? HotkeyPressed;

    /// <summary>The gesture currently registered, or null if none.</summary>
    HotkeyGesture? ActiveGesture { get; }

    /// <summary>
    /// Replaces the active registration.
    /// </summary>
    /// <returns>False when the shortcut is already claimed by another process.</returns>
    bool TryRegister(HotkeyGesture gesture);

    void Unregister();
}