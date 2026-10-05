using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Capture;
using Xunit;

namespace ScreenRegionOcr.Tests;

/// <summary>
/// Exercises <see cref="ScreenCaptureService"/>'s pure image transforms. Only the
/// cropping path is covered, because it needs no screen access.
/// </summary>
[SupportedOSPlatform("windows")]
public class ScreenCaptureServiceTests
{
    private readonly ScreenCaptureService _service = new();

    [Fact]
    public async Task Crop_returns_the_region_offset_within_the_capture()
    {
        // 4x4: red on the left half, blue on the right half.
        var image = CreateGradient(4, 4);
        var origin = new ScreenRegion(0, 0, 4, 4);

        // Right half, i.e. capture-local x = 2..4.
        var cropped = await _service.CropAsync(image, origin, new ScreenRegion(2, 0, 2, 4));

        using var decoded = Decode(cropped);

        Assert.Equal(2, decoded.Width);
        Assert.Equal(4, decoded.Height);
        Assert.Equal(Color.Blue.ToArgb(), decoded.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public async Task Crop_translates_negative_origin_coordinates()
    {
        // A secondary monitor left of the primary produces a capture whose virtual
        // origin is negative. The region must still map to the right pixels.
        var image = CreateGradient(4, 4);
        var origin = new ScreenRegion(-1920, 0, 4, 4);

        // Virtual x = -1920 is capture-local 0; virtual x = -1918 is capture-local 2.
        var cropped = await _service.CropAsync(image, origin, new ScreenRegion(-1918, 0, 2, 4));

        using var decoded = Decode(cropped);

        Assert.Equal(2, decoded.Width);
        Assert.Equal(4, decoded.Height);
        Assert.Equal(Color.Blue.ToArgb(), decoded.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public async Task Crop_clamps_a_region_that_runs_past_the_capture_edge()
    {
        var image = CreateGradient(4, 4);
        var origin = new ScreenRegion(0, 0, 4, 4);

        var cropped = await _service.CropAsync(image, origin, new ScreenRegion(2, 2, 100, 100));

        using var decoded = Decode(cropped);

        Assert.Equal(2, decoded.Width);
        Assert.Equal(2, decoded.Height);
    }

    [Fact]
    public async Task Crop_rejects_an_empty_origin()
    {
        var image = CreateGradient(4, 4);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CropAsync(image, ScreenRegion.Empty, new ScreenRegion(0, 0, 2, 2)));
    }

    [Fact]
    public async Task Crop_rejects_an_empty_region()
    {
        var image = CreateGradient(4, 4);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CropAsync(image, new ScreenRegion(0, 0, 4, 4), ScreenRegion.Empty));
    }

    private static byte[] CreateGradient(int width, int height)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            bitmap.SetPixel(x, y, x < width / 2 ? Color.Red : Color.Blue);

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static Bitmap Decode(byte[] png)
    {
        using var stream = new MemoryStream(png);
        return new Bitmap(stream);
    }
}
