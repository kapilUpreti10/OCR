using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Input;

/// <summary>
/// Global hotkey implementation on top of the Win32 <c>RegisterHotKey</c> API.
/// The messages are received by a message-only window, so no visible window is needed.
/// </summary>
public sealed class GlobalHotkeyService : IGlobalHotkeyService
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0xBEEF;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeNativeWindowHandle();

    private readonly HwndSource _source;
    private readonly object _gate = new();

    private HotkeyGesture? _active;
    private bool _disposed;

    public GlobalHotkeyService()
    {
        // A message-only window (HWND_MESSAGE) receives WM_HOTKEY without ever being shown.
        var parameters = new HwndSourceParameters("ScreenRegionOcr.HotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
        };

        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public event EventHandler<HotkeyGesture>? HotkeyPressed;

    public HotkeyGesture? ActiveGesture
    {
        get { lock (_gate) return _active; }
    }

    public bool TryRegister(HotkeyGesture gesture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var modifiers = HotkeyInterop.ToWin32Modifiers(gesture.Modifiers);
        var virtualKey = HotkeyInterop.ToVirtualKey(gesture.Key);

        if (modifiers == 0)
            throw new ArgumentException("At least one modifier key is required.", nameof(gesture));

        if (virtualKey == 0)
            throw new ArgumentException($"Key '{gesture.Key}' cannot be used as a global hotkey.", nameof(gesture));

        lock (_gate)
        {
            UnregisterCore();

            if (!RegisterHotKey(_source.Handle, HotkeyId, modifiers, (uint)virtualKey))
            {
                // ERROR_HOTKEY_ALREADY_REGISTERED == 1409
                _active = null;
                return false;
            }

            _active = gesture;
            return true;
        }
    }

    public void Unregister()
    {
        lock (_gate)
        {
            UnregisterCore();
            _active = null;
        }
    }

    private void UnregisterCore()
    {
        if (_source.Handle != nint.Zero)
            UnregisterHotKey(_source.Handle, HotkeyId);
    }

    private nint WndProc(nint hWnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg != WmHotkey || wParam.ToInt32() != HotkeyId) return nint.Zero;

        var gesture = ActiveGesture;
        if (gesture is { } value)
            HotkeyPressed?.Invoke(this, value);

        handled = true;
        return nint.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;

        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}