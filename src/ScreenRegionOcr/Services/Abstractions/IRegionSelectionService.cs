using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Shows the region-selection surface and returns what the user picked.
/// </summary>
public interface IRegionSelectionService
{
    /// <summary>
    /// Presents the overlay on top of <paramref name="backgroundImage"/> and waits for the
    /// user to drag a rectangle. <paramref name="origin"/> is the virtual-screen region the
    /// image covers, so returned coordinates map back to real screen pixels.
    /// Returns <see langword="null"/> if the user cancels with Esc or a right click.
    /// </summary>
    Task<ScreenRegion?> SelectRegionAsync(
        byte[] backgroundImage,
        ScreenRegion origin,
        CancellationToken cancellationToken = default);
}