using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Captures pixels from the screen into encoded image bytes.
/// </summary>
public interface IScreenCaptureService
{
    /// <summary>
    /// Bounding box of the entire virtual desktop in physical pixels.
    /// </summary>
    ScreenRegion GetVirtualScreenBounds();

    /// <summary>
    /// Bounding box of the primary display in virtual-screen physical pixels.
    /// </summary>
    ScreenRegion GetPrimaryScreenBounds();

    /// <summary>
    /// Captures a sub-region. The region must be expressed in virtual-screen
    /// physical pixel coordinates.
    /// </summary>
    Task<byte[]> CaptureRegionAsync(ScreenRegion region, CancellationToken cancellationToken = default);

    /// <summary>
    /// Crops an already-captured image without touching the screen again.
    /// This avoids re-rendering (and therefore re-capturing) our own overlay window.
    /// </summary>
    /// <param name="imageBytes">A capture covering exactly <paramref name="origin"/>.</param>
    /// <param name="origin">
    /// Virtual-screen region the capture covers. <paramref name="region"/> is translated
    /// into capture-local coordinates using it.
    /// </param>
    Task<byte[]> CropAsync(
        ReadOnlyMemory<byte> imageBytes,
        ScreenRegion origin,
        ScreenRegion region,
        CancellationToken cancellationToken = default);
}