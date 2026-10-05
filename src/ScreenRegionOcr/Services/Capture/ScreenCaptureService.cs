using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.Versioning;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;
using Drawing2DCompositingMode = System.Drawing.Drawing2D.CompositingMode;

namespace ScreenRegionOcr.Services.Capture;

/// <summary>
/// Screen capture built on GDI+ <c>CopyFromScreen</c>. Produces PNG bytes so that
/// everything downstream is independent of any particular imaging library.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ScreenCaptureService : IScreenCaptureService
{
    /// <summary>GDI+ refuses bitmaps larger than this on either edge.</summary>
    private const int MaxEdgeLength = 32000;

    public ScreenRegion GetVirtualScreenBounds()
    {
        // GetSystemMetrics reports the union of all monitors in physical pixels and
        // correctly yields negative X/Y for displays placed left of or above the primary
        // one. (SM_XVIRTUALSCREEN / SM_YVIRTUALSCREEN / SM_CXVIRTUALSCREEN / SM_CYVIRTUALSCREEN)
        var x = GetSystemMetrics(SM.XVirtualScreen);
        var y = GetSystemMetrics(SM.YVirtualScreen);
        var width = GetSystemMetrics(SM.CXVirtualScreen);
        var height = GetSystemMetrics(SM.CYVirtualScreen);

        return new ScreenRegion(x, y, width, height);
    }

    /// <summary>
    /// The primary display sits at the virtual-screen origin, so its bounds are just
    /// the primary width/height. <c>SM_CXSCREEN</c>/<c>SM_CYSCREEN</c> already report
    /// physical pixels under per-monitor DPI awareness.
    /// </summary>
    public ScreenRegion GetPrimaryScreenBounds()
    {
        var width = GetSystemMetrics(SM.CXScreen);
        var height = GetSystemMetrics(SM.CYScreen);

        return new ScreenRegion(0, 0, width, height);
    }

    private static class SM
    {
        public const int CXScreen = 0;
        public const int CYScreen = 1;

        public const int XVirtualScreen = 76;
        public const int YVirtualScreen = 77;
        public const int CXVirtualScreen = 78;
        public const int CYVirtualScreen = 79;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    public Task<byte[]> CaptureRegionAsync(ScreenRegion region, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Grab(region));
    }

    public Task<byte[]> CropAsync(
        ReadOnlyMemory<byte> imageBytes,
        ScreenRegion origin,
        ScreenRegion region,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (imageBytes.IsEmpty)
            throw new ArgumentException("Image data is empty.", nameof(imageBytes));

        if (origin.IsEmpty)
            throw new ArgumentException("Origin region is empty.", nameof(origin));

        if (region.IsEmpty)
            throw new ArgumentException("Region is empty.", nameof(region));

        return Task.FromResult(Crop(imageBytes.Span, origin, region));
    }

    private static byte[] Grab(ScreenRegion region)
    {
        Validate(region);

        // Format32bppRgb has no alpha channel; Tesseract misreads transparent PNGs.
        using var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);

        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(
                region.X,
                region.Y,
                0,
                0,
                new Size(region.Width, region.Height),
                CopyPixelOperation.SourceCopy);
        }

        return EncodePng(bitmap);
    }

    private static byte[] Crop(ReadOnlySpan<byte> png, ScreenRegion origin, ScreenRegion region)
    {
        using var source = Decode(png);

        // Translate virtual-screen coordinates into capture-local ones. On a multi-monitor
        // layout the origin can sit at negative X/Y (display left of / above the primary),
        // so this offset is what keeps a selection on a secondary monitor aligned.
        var left = region.X - origin.X;
        var top = region.Y - origin.Y;

        // Clamp to the captured bitmap: the user's drag may run a few pixels past the edge.
        var left0 = Math.Clamp(left, 0, source.Width);
        var top0 = Math.Clamp(top, 0, source.Height);
        var right = Math.Clamp(region.Right - origin.X, left0, source.Width);
        var bottom = Math.Clamp(region.Bottom - origin.Y, top0, source.Height);

        var width = Math.Max(1, right - left0);
        var height = Math.Max(1, bottom - top0);

        using var destination = new Bitmap(width, height, PixelFormat.Format32bppRgb);

        using (var graphics = Graphics.FromImage(destination))
        {
            graphics.CompositingMode = Drawing2DCompositingMode.SourceCopy;

            graphics.DrawImage(
                source,
                new Rectangle(0, 0, width, height),
                new Rectangle(left0, top0, width, height),
                GraphicsUnit.Pixel);
        }

        return EncodePng(destination);
    }

    private static Bitmap Decode(ReadOnlySpan<byte> png)
    {
        using var stream = new MemoryStream(png.ToArray(), writable: false);
        using var decoded = new Bitmap(stream);

        // Normalise the pixel format so callers always get 32bpp regardless of source.
        return decoded.Clone(new Rectangle(0, 0, decoded.Width, decoded.Height), PixelFormat.Format32bppRgb);
    }

    private static void Validate(ScreenRegion region)
    {
        if (region.IsEmpty)
            throw new ArgumentException($"Region must have a positive size, got {region}.", nameof(region));

        if (region.Width > MaxEdgeLength || region.Height > MaxEdgeLength)
            throw new ArgumentOutOfRangeException(
                nameof(region),
                region,
                $"Region exceeds the maximum bitmap dimension of {MaxEdgeLength}px.");
    }

    private static byte[] EncodePng(Bitmap bitmap)
    {
        using var stream = new MemoryStream(capacity: 64 * 1024);

        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}