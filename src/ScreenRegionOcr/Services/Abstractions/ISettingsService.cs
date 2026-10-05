using ScreenRegionOcr.Models;

namespace ScreenRegionOcr.Services.Abstractions;

/// <summary>
/// Loads and persists <see cref="AppSettings"/>.
/// </summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    event EventHandler? SettingsChanged;

    void Load();

    void Save(AppSettings settings);
}