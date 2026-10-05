using System.Windows.Input;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Maps WPF input types onto the Win32 values required by <c>RegisterHotKey</c>.
/// </summary>
public static class HotkeyInterop
{
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;

    public static uint ToWin32Modifiers(ModifierKeys modifiers)
    {
        uint value = 0;

        if (modifiers.HasFlag(ModifierKeys.Alt)) value |= MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Control)) value |= MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift)) value |= MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Windows)) value |= MOD_WIN;

        return value;
    }

    /// <summary>
    /// Returns the Win32 virtual-key code for a WPF <see cref="Key"/>, or 0 when the key
    /// cannot be used in a system-wide hotkey (modifier-only keys, dead keys, etc.).
    /// </summary>
    public static int ToVirtualKey(Key key)
    {
        if (key == Key.None) return 0;

        if (key >= Key.A && key <= Key.Z)
            return 0x41 + (key - Key.A);

        if (key >= Key.D0 && key <= Key.D9)
            return 0x30 + (key - Key.D0);

        if (key >= Key.F1 && key <= Key.F12)
            return 0x70 + (key - Key.F1);

        if (key >= Key.NumPad0 && key <= Key.NumPad9)
            return 0x60 + (key - Key.NumPad0);

        // For anything not covered above, fall back to the platform's own translation.
        var native = KeyInterop.VirtualKeyFromKey(key);
        return native == -1 ? 0 : native;
    }
}