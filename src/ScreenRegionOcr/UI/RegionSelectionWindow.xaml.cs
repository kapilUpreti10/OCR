using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.UI;

/// <summary>
/// Full-screen overlay that lets the user drag out a rectangle.
/// <para>
/// The overlay shows a frozen snapshot of the desktop so the selection can be made
/// over static content, and so the overlay itself never ends up inside the capture.
/// </para>
/// <para>
/// DPI note: the window is laid out in device-independent units, while the
/// screenshot is in physical pixels. The two are related through
/// <see cref="PhysicalScaleX"/>/<see cref="PhysicalScaleY"/>, which is measured from
/// the real bitmap size rather than assumed to be 1.0.
/// </para>
/// </summary>
public sealed partial class RegionSelectionWindow : Window
{
    private readonly TaskCompletionSource<ScreenRegion?> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ScreenRegion _origin;
    private Point _dragAnchor;
    private bool _isDragging;

    public RegionSelectionWindow()
    {
        InitializeComponent();

        Loaded += OnLoaded;
        KeyDown += OnKeyDown;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseRightButtonDown += OnMouseRightButtonDown;
        MouseMove += OnMouseMove;
        Closing += OnClosing;
    }

    /// <summary>Physical pixels per DIP horizontally.</summary>
    private double PhysicalScaleX { get; set; } = 1.0;

    /// <summary>Physical pixels per DIP vertically.</summary>
    private double PhysicalScaleY { get; set; } = 1.0;

    public static async Task<ScreenRegion?> ShowAsync(
        byte[] screenPng,
        ScreenRegion virtualScreen,
        int minimumSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(screenPng);

        var window = new RegionSelectionWindow
        {
            MinimumSelectionSize = Math.Max(1, minimumSize),
        };
        window._origin = virtualScreen;

        try
        {
            window.SetFrozenBackground(screenPng, virtualScreen);

            using var registration = cancellationToken.Register(() =>
                window.Dispatcher.Invoke(window.Close));

            window.ShowDialog();
            return await window._completion.Task.ConfigureAwait(true);
        }
        finally
        {
            window.Close();
        }
    }

    private int MinimumSelectionSize { get; init; } = 8;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionOverVirtualScreen();

        // Take focus so Esc is delivered to this window even if the previous
        // active window belonged to a full-screen application.
        Activate();
        Keyboard.Focus(this);
    }

    private void SetFrozenBackground(byte[] png, ScreenRegion virtualScreen)
    {
        var bitmap = LoadBitmap(png);

        // Declaring 96 DPI makes the Image control treat one bitmap pixel as one
        // device-independent unit, which keeps the preview aligned with the cursor.
        bitmap.Freeze();

        BackgroundImage.Source = bitmap;
        BackgroundImage.Stretch = Stretch.Uniform;
        BackgroundImage.Visibility = Visibility.Visible;

        _origin = virtualScreen;

        UpdateScale(bitmap);
        RebuildScrim(null);
    }

    private static BitmapImage LoadBitmap(byte[] png)
    {
        using var stream = new MemoryStream(png, writable: false);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.StreamSource = stream;
        bitmap.EndInit();

        return bitmap;
    }

    private void PositionOverVirtualScreen()
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    /// <summary>
    /// Derives the physical-pixel-per-DIP ratios from the actual bitmap size, so the
    /// preview stays correct on 125%/150% scaled and multi-monitor setups.
    /// </summary>
    private void UpdateScale(BitmapSource bitmap)
    {
        if (bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0) return;
        if (Width <= 0 || Height <= 0) return;

        PhysicalScaleX = bitmap.PixelWidth / Width;
        PhysicalScaleY = bitmap.PixelHeight / Height;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _dragAnchor = e.GetPosition(Root);

        CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;

        var current = e.GetPosition(Root);
        var rect = SelectionBounds(_dragAnchor, current);

        SelectionBorder.Visibility = Visibility.Visible;
        SelectionBorder.Margin = new Thickness(rect.Left, rect.Top, 0, 0);
        SelectionBorder.Width = rect.Width;
        SelectionBorder.Height = rect.Height;

        SizeText.Text = $"{PhysicalWidth(rect)} x {PhysicalHeight(rect)} px";
        SizeBadge.Visibility = Visibility.Visible;
        SizeBadge.Margin = new Thickness(rect.Left + 12, rect.Top + 12, 0, 0);

        RebuildScrim(rect);
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;

        _isDragging = false;
        ReleaseMouseCapture();

        var rect = SelectionBounds(_dragAnchor, e.GetPosition(Root));
        var width = PhysicalWidth(rect);
        var height = PhysicalHeight(rect);

        if (width < MinimumSelectionSize || height < MinimumSelectionSize)
        {
            // Too small to be useful: clear the selection and let the user try again.
            SelectionBorder.Visibility = Visibility.Collapsed;
            SizeBadge.Visibility = Visibility.Collapsed;
            RebuildScrim(null);
            return;
        }

        _completion.TrySetResult(ToScreenRegion(rect));
        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;

        _completion.TrySetResult(null);
        Close();
        e.Handled = true;
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Right click cancels, matching the Esc affordance shown in the HUD.
        _completion.TrySetResult(null);
        Close();
        e.Handled = true;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Covers Alt+F4 and the window-manager close button.
        _completion.TrySetResult(null);
    }

    private Rect SelectionBounds(Point start, Point end) => new(
        Math.Min(start.X, end.X),
        Math.Min(start.Y, end.Y),
        Math.Abs(end.X - start.X),
        Math.Abs(end.Y - start.Y));

    private int PhysicalWidth(Rect rect) => (int)Math.Round(rect.Width * PhysicalScaleX);

    private int PhysicalHeight(Rect rect) => (int)Math.Round(rect.Height * PhysicalScaleY);

    /// <summary>
    /// Converts a window-relative rectangle into virtual-screen physical pixel
    /// coordinates, which is what the capture service expects.
    /// </summary>
    private ScreenRegion ToScreenRegion(Rect rect)
    {
        var x = _origin.X + (int)Math.Round(rect.Left * PhysicalScaleX);
        var y = _origin.Y + (int)Math.Round(rect.Top * PhysicalScaleY);

        return new ScreenRegion(x, y, PhysicalWidth(rect), PhysicalHeight(rect));
    }

    /// <summary>
    /// Draws the dimming layer with a hole where the selection sits, so the chosen
    /// area stays fully bright.
    /// </summary>
    private void RebuildScrim(Rect? selection)
    {
        var outer = new Rect(0, 0, Width, Height);

        if (selection is not { } inner || inner.Width <= 0 || inner.Height <= 0)
        {
            ScrimPath.Data = new RectangleGeometry(outer);
            return;
        }

        var outerGeometry = new RectangleGeometry(outer);
        var combined = new CombinedGeometry(GeometryCombineMode.Exclude, outerGeometry, new RectangleGeometry(inner));
        ScrimPath.Data = combined;
    }
}