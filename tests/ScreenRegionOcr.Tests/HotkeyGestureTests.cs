using System.Windows.Input;
using ScreenRegionOcr.Models;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class HotkeyGestureTests
{
    [Theory]
    [InlineData("Ctrl+Shift+O")]
    [InlineData("ctrl+shift+o")]
    [InlineData("CTRL+SHIFT+O")]
    [InlineData("Control + Shift + O")]
    [InlineData("Alt+F9")]
    [InlineData("Ctrl+Alt+C")]
    [InlineData("Win+Shift+S")]
    public void TryParse_accepts_valid_shortcuts(string input)
    {
        var parsed = HotkeyGesture.TryParse(input, out var gesture);

        Assert.True(parsed);
        Assert.NotEqual(Key.None, gesture.Key);
    }

    [Fact]
    public void TryParse_reads_modifiers_correctly()
    {
        Assert.True(HotkeyGesture.TryParse("Ctrl+Shift+O", out var gesture));

        Assert.Equal(ModifierKeys.Control | ModifierKeys.Shift, gesture.Modifiers);
        Assert.Equal(Key.O, gesture.Key);
        Assert.Equal("Ctrl+Shift+O", gesture.ToString());
    }

    [Fact]
    public void TryParse_maps_a_bare_letter_key()
    {
        Assert.True(HotkeyGesture.TryParse("Alt+P", out var gesture));

        Assert.Equal(ModifierKeys.Alt, gesture.Modifiers);
        Assert.Equal(Key.P, gesture.Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("O")]           // bare key, no modifier — would swallow normal typing
    [InlineData("Ctrl+")]       // modifier only, no key
    [InlineData("+Shift+O")]    // leading empty segment
    [InlineData("Shift++O")]    // empty segment in the middle
    [InlineData("Ctrl+Shift+")] // trailing empty segment
    [InlineData("Ctrl+NotAKey")]
    [InlineData("Shift+O+P")]   // two non-modifier tokens
    [InlineData("NotAKey+O")]   // unknown modifier
    public void TryParse_rejects_invalid_shortcuts(string? input)
    {
        Assert.False(HotkeyGesture.TryParse(input, out _));
    }

    [Fact]
    public void ToString_round_trips_through_TryParse()
    {
        Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+Shift+F5", out var original));
        Assert.True(HotkeyGesture.TryParse(original.ToString(), out var reparsed));

        Assert.Equal(original, reparsed);
    }

    [Theory]
    [InlineData("Ctrl+F1", Key.F1)]
    [InlineData("Ctrl+D0", Key.D0)]
    [InlineData("Ctrl+A", Key.A)]
    [InlineData("Ctrl+Z", Key.Z)]
    public void TryParse_handles_digits_and_function_keys(string input, Key expectedKey)
    {
        Assert.True(HotkeyGesture.TryParse(input, out var gesture));
        Assert.Equal(expectedKey, gesture.Key);
    }
}