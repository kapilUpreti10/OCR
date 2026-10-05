using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Configuration;

/// <summary>
/// Persists <see cref="AppSettings"/> as JSON under
/// <c>%APPDATA%\ScreenRegionOcr\settings.json</c>.
/// </summary>
public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _gate = new();

    public JsonSettingsService(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(DefaultDirectory, "settings.json");
    }

    public AppSettings Current { get; private set; } = new();

    public string FilePath { get; }

    public event EventHandler? SettingsChanged;

    private static string DefaultDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ScreenRegionOcr");

    public void Load()
    {
        lock (_gate)
        {
            Current = ReadFromDisk() ?? new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_gate)
        {
            Current = settings;
            WriteToDisk(settings);
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private AppSettings? ReadFromDisk()
    {
        if (!File.Exists(FilePath)) return null;

        try
        {
            var json = File.ReadAllText(FilePath);

            return JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Corrupt or unreadable settings must never stop the app from starting.
            return null;
        }
    }

    private void WriteToDisk(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(FilePath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(settings, SerializerOptions);
        File.WriteAllText(FilePath, json);
    }
}