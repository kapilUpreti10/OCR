using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;
using ScreenRegionOcr.UI;

namespace ScreenRegionOcr.Services.Selection;

/// <summary>
/// Bridges the <see cref="IRegionSelectionService"/> contract to the WPF overlay.
/// Keeping this separate means the selection surface can be replaced (for example
/// by a WinUI or Avalonia window) without touching the capture or OCR layers.
/// </summary>
public sealed class WpfRegionSelectionService : IRegionSelectionService
{
    private readonly int _minimumSize;

    public WpfRegionSelectionService(int minimumSize)
    {
        _minimumSize = Math.Max(1, minimumSize);
    }

    public Task<ScreenRegion?> SelectRegionAsync(
        byte[] backgroundImage,
        ScreenRegion origin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backgroundImage);

        if (origin.IsEmpty)
            throw new ArgumentException("Origin region must have a positive size.", nameof(origin));

        return RegionSelectionWindow.ShowAsync(backgroundImage, origin, _minimumSize, cancellationToken);
    }
}