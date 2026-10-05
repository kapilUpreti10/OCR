using System.Windows.Input;

namespace ScreenRegionOcr.Models;

/// <summary>
/// A keyboard shortcut, stored in a UI-framework-independent textual form so it can
/// be persisted and edited by the user. Parsed into WPF <see cref="ModifierKeys"/> /
/// <see cref="Key"/> values at registration time.
/// </summary>
public readonly record struct HotkeyGesture(ModifierKeys Modifiers, Key Key)
{
    public static HotkeyGesture Default => new(ModifierKeys.Control | ModifierKeys.Shift, Key.O);

    public override string ToString()
    {
        var parts = new List<string>(5);

        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");

        parts.Add(Key.ToString());
        return string.Join('+', parts);
    }

    /// <summary>
    /// Parses strings such as "Ctrl+Shift+O" or "Alt+F4".
    /// The last token is the key; every preceding token must be a modifier.
    /// </summary>
    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var tokens = text.Split('+', StringSplitOptions.TrimEntries);
        if (tokens.Length == 0) return false;

        // Reject empty segments so inputs like "+Shift+O" or "Ctrl+" are treated as
        // malformed rather than silently re-interpreted as a valid shortcut.
        if (tokens.Any(static t => t.Length == 0)) return false;

        var modifiers = ModifierKeys.None;

        for (var i = 0; i < tokens.Length - 1; i++)
        {
            switch (tokens[i].ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= ModifierKeys.Control;
                    break;
                case "alt":
                    modifiers |= ModifierKeys.Alt;
                    break;
                case "shift":
                    modifiers |= ModifierKeys.Shift;
                    break;
                case "win" or "windows" or "meta":
                    modifiers |= ModifierKeys.Windows;
                    break;
                default:
                    return false;
            }
        }

        // A bare key with no modifier would swallow normal typing across the whole desktop.
        if (modifiers == ModifierKeys.None) return false;

        if (!Enum.TryParse<Key>(tokens[^1], ignoreCase: true, out var key) || key == Key.None)
            return false;

        gesture = new HotkeyGesture(modifiers, key);
        return true;
    }
}