using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Imaging;

/// <summary>
/// Prepares a captured bitmap for recognition:
/// <list type="bullet">
///   <item>converts to grayscale, which measurably improves Tesseract's accuracy on screenshots;</item>
///   <item>stretches contrast, so anti-aliased text on a coloured background still separates;</item>
///   <item>inverts the image when the background is darker than the glyphs;</item>
///   <item>upscales small selections, because Tesseract wants a minimum glyph height of roughly 20px.</item>
/// </list>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ImagePreprocessor : IImagePreprocessor
{
    /// <summary>Below this height, small UI text is upscaled to help character segmentation.</summary>
    private const int MinimumHeightForNativeScale = 40;

    /// <summary>Upper bound on upscaling so a large selection is never inflated needlessly.</summary>
    private const int MaximumEdgeLength = 8000;

    private readonly double _contrastFactor;
    private readonly bool _upscaleSmallImages;

    public ImagePreprocessor(double contrastFactor = 1.35, bool upscaleSmallImages = true)
    {
        _contrastFactor = contrastFactor;
        _upscaleSmallImages = upscaleSmallImages;
    }

    public Task<byte[]> ProcessAsync(ReadOnlyMemory<byte> imageBytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (imageBytes.IsEmpty) return Task.FromResult(imageBytes.ToArray());

        try
        {
            return Task.FromResult(Process(imageBytes.Span));
        }
        catch (Exception)
        {
            // Preprocessing is an optimisation. If it fails for any reason the engine
            // can still read the original PNG, so pass the input through untouched.
            return Task.FromResult(imageBytes.ToArray());
        }
    }

    private byte[] Process(ReadOnlySpan<byte> png)
    {
        using var source = Decode(png);

        var scale = ResolveScale(source);
        using var scaled = ScaleIfNeeded(source, scale);

        var grayscale = ToGrayscale(scaled);
        var (min, max) = grayscale.GetRange();

        var stretched = ApplyContrast(grayscale, min, max);
        stretched = InvertIfNeeded(stretched);

        using var output = stretched.ToBitmap();
        return EncodePng(output);
    }

    private double ResolveScale(Bitmap source)
    {
        if (!_upscaleSmallImages) return 1.0;

        var smallestEdge = Math.Min(source.Width, source.Height);
        if (smallestEdge <= 0 || smallestEdge >= MinimumHeightForNativeScale) return 1.0;

        var scale = (double)MinimumHeightForNativeScale / smallestEdge;

        // Never inflate either edge past the bitmap limit.
        var maxAllowed = (double)MaximumEdgeLength / Math.Max(source.Width, source.Height);

        return Math.Clamp(scale, 1.0, Math.Max(1.0, maxAllowed));
    }

    private static Bitmap ScaleIfNeeded(Bitmap source, double scale)
    {
        if (Math.Abs(scale - 1.0) < 0.01) return source;

        var width = Math.Clamp((int)Math.Round(source.Width * scale), 1, MaximumEdgeLength);
        var height = Math.Clamp((int)Math.Round(source.Height * scale), 1, MaximumEdgeLength);

        var scaled = new Bitmap(width, height, PixelFormat.Format32bppRgb);

        using var graphics = Graphics.FromImage(scaled);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        graphics.DrawImage(source, new Rectangle(0, 0, width, height));

        return scaled;
    }

    private static Bitmap Decode(ReadOnlySpan<byte> png)
    {
        using var stream = new MemoryStream(png.ToArray(), writable: false);
        using var decoded = new Bitmap(stream);

        return decoded.Clone(
            new Rectangle(0, 0, decoded.Width, decoded.Height),
            PixelFormat.Format32bppRgb);
    }

    private static byte[] EncodePng(Bitmap bitmap)
    {
        using var stream = new MemoryStream(capacity: 64 * 1024);
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static GrayscaleImage ToGrayscale(Bitmap bitmap)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        var stride = width * 3;

        var pixels = new byte[stride * height];
        var data = bitmap.LockBits(
            new Rectangle(0, 0, width, height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppRgb);

        try
        {
            unsafe
            {
                var source = (byte*)data.Scan0;
                var rowBytes = data.Stride;

                for (var y = 0; y < height; y++)
                {
                    var sourceRow = source + (y * rowBytes);
                    var targetRow = y * stride;

                    for (var x = 0; x < width; x++)
                    {
                        var offset = x * 4;

                        // BGRA in memory. The luma coefficients below are the ITU-R BT.601 weights.
                        var b = sourceRow[offset];
                        var g = sourceRow[offset + 1];
                        var r = sourceRow[offset + 2];

                        var luma = (byte)((r * 0.299) + (g * 0.587) + (b * 0.114));
                        pixels[targetRow + (x * 3)] = luma;
                        pixels[targetRow + (x * 3) + 1] = luma;
                        pixels[targetRow + (x * 3) + 2] = luma;
                    }
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        return new GrayscaleImage(width, height, stride, pixels);
    }

    

    private static GrayscaleImage ApplyContrast(GrayscaleImage source, byte min, byte max)
    {
        var range = max - min;

        // A flat image has nothing to stretch; leave it alone.
        if (range < 8) return source;

        var pixels = source.Pixels;
        var count = source.Width * source.Height;

        for (var i = 0; i < count; i++)
        {
            var value = pixels[i * 3];

            // Linear stretch of [min, max] onto [0, 255].
            var normalized = (value - min) * 255f / range;
            pixels[i * 3] = pixels[(i * 3) + 1] = pixels[(i * 3) + 2] = (byte)Math.Clamp(normalized, 0, 255);
        }

        return source;
    }

    private static GrayscaleImage InvertIfNeeded(GrayscaleImage image)
    {
        // Sample the border: for light text on a dark background the border is dark.
        var sample = SampleBorder(image);
        if (sample >= 96) return image;

        var pixels = image.Pixels;
        var count = image.Width * image.Height;

        for (var i = 0; i < count; i++)
        {
            var inverted = (byte)(255 - pixels[i * 3]);
            pixels[i * 3] = pixels[(i * 3) + 1] = pixels[(i * 3) + 2] = inverted;
        }

        return image;
    }

    private static int SampleBorder(GrayscaleImage image)
    {
        long total = 0;
        var samples = 0;

        void Add(int x, int y)
        {
            if (x < 0 || y < 0 || x >= image.Width || y >= image.Height) return;
            total += image.Pixels[((y * image.Width) + x) * 3];
            samples++;
        }

        for (var x = 0; x < image.Width; x++)
        {
            Add(x, 0);
            Add(x, image.Height - 1);
        }

        for (var y = 0; y < image.Height; y++)
        {
            Add(0, y);
            Add(image.Width - 1, y);
        }

        return samples == 0 ? 255 : (int)(total / samples);
    }

    private readonly record struct GrayscaleImage(int Width, int Height, int Stride, byte[] Pixels)
    {
        public (byte Min, byte Max) GetRange()
        {
            var min = byte.MaxValue;
            var max = byte.MinValue;
            var count = Width * Height;

            for (var i = 0; i < count; i++)
            {
                var value = Pixels[i * 3];
                if (value < min) min = value;
                if (value > max) max = value;
            }

            return (min, max);
        }

        public Bitmap ToBitmap()
        {
            var bitmap = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
            var data = bitmap.LockBits(
                new Rectangle(0, 0, Width, Height),
                ImageLockMode.WriteOnly,
                PixelFormat.Format24bppRgb);

            try
            {
                unsafe
                {
                    var destination = (byte*)data.Scan0;
                    var rowBytes = data.Stride;

                    for (var y = 0; y < Height; y++)
                    {
                        var targetRow = destination + (y * rowBytes);
                        var sourceRow = y * Stride;

                        for (var x = 0; x < Width; x++)
                        {
                            targetRow[x * 3] = Pixels[sourceRow + (x * 3)];
                            targetRow[(x * 3) + 1] = Pixels[sourceRow + (x * 3) + 1];
                            targetRow[(x * 3) + 2] = Pixels[sourceRow + (x * 3) + 2];
                        }
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            return bitmap;
        }
    }
}