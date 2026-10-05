using System.Drawing;

namespace ScreenRegionOcr.Models;

/// <summary>
/// A rectangular region in virtual-screen pixel coordinates (physical device pixels,
/// origin at the top-left of the primary display, negative values allowed on
/// multi-monitor layouts where secondary displays sit left/above the primary).
/// </summary>
public readonly record struct ScreenRegion(int X, int Y, int Width, int Height)
{
    public static ScreenRegion Empty => new(0, 0, 0, 0);

    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public long Area => (long)Width * Height;

    public bool Contains(int px, int py) => px >= X && px < Right && py >= Y && py < Bottom;

    /// <summary>
    /// Normalises a drag from any corner into a positive-extent rectangle.
    /// </summary>
    public static ScreenRegion FromCorners(int x1, int y1, int x2, int y2)
    {
        var left = Math.Min(x1, x2);
        var top = Math.Min(y1, y2);
        var width = Math.Abs(x2 - x1);
        var height = Math.Abs(y2 - y1);
        return new ScreenRegion(left, top, width, height);
    }

    public Rectangle ToRectangle() => new(X, Y, Width, Height);

    public override string ToString() => $"({X},{Y}) {Width}x{Height}";
}