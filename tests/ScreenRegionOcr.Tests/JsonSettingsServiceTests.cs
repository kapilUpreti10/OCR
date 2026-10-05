using ScreenRegionOcr.Models;
using ScreenRegionOcr.Services.Abstractions;
using ScreenRegionOcr.Services.Configuration;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class JsonSettingsServiceTests
{
    [Fact]
    public void Load_returns_defaults_when_file_is_missing()
    {
        var path = UniquePath();
        var service = new JsonSettingsService(path);

        service.Load();

        Assert.Equal("eng", service.Current.Language);
        Assert.Equal("Ctrl+Shift+O", service.Current.Hotkey);
        Assert.True(service.Current.AutoCopyToClipboard);
        Assert.True(service.Current.ShowPreviewWindow);
    }

    [Fact]
    public void Save_then_Load_round_trips_every_field()
    {
        var path = UniquePath();

        try
        {
            var service = new JsonSettingsService(path);
            var settings = new AppSettings
            {
                Language = "fra",
                Hotkey = "Alt+F9",
                AutoCopyToClipboard = false,
                ShowPreviewWindow = false,
                PreprocessImage = false,
                UpscaleSmallImages = false,
                CaptureVirtualScreen = false,
                PlaySoundOnSuccess = false,
                MinimumSelectionSize = 42,
                MinimumConfidence = 62,
            };

            service.Save(settings);
            Assert.True(File.Exists(path));

            var reloaded = new JsonSettingsService(path);
            reloaded.Load();

            Assert.Equal("fra", reloaded.Current.Language);
            Assert.Equal("Alt+F9", reloaded.Current.Hotkey);
            Assert.False(reloaded.Current.AutoCopyToClipboard);
            Assert.False(reloaded.Current.ShowPreviewWindow);
            Assert.False(reloaded.Current.PreprocessImage);
            Assert.False(reloaded.Current.UpscaleSmallImages);
            Assert.False(reloaded.Current.CaptureVirtualScreen);
            Assert.False(reloaded.Current.PlaySoundOnSuccess);
            Assert.Equal(42, reloaded.Current.MinimumSelectionSize);
            Assert.Equal(62, reloaded.Current.MinimumConfidence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SettingsChanged_is_raised_on_save()
    {
        var path = UniquePath();

        try
        {
            var service = new JsonSettingsService(path);
            var raised = false;

            service.SettingsChanged += (_, _) => raised = true;
            service.Save(new AppSettings());

            Assert.True(raised);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults_instead_of_throwing()
    {
        var path = UniquePath();

        try
        {
            File.WriteAllText(path, "{ this is not valid json !!!");

            var service = new JsonSettingsService(path);

            Assert.Equal("eng", service.Current.Language);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ToOcrOptions_maps_settings_into_engine_options()
    {
        var settings = new AppSettings
        {
            Language = "deu",
            MinimumConfidence = 70,
            PreprocessImage = true,
        };

        var options = settings.ToOcrOptions();

        Assert.Equal("deu", options.Language);
        Assert.Equal(PageSegMode.Auto, options.PageSegMode);
        Assert.Equal(70, options.MinConfidence);
        Assert.True(options.Preprocess);
    }

    private static string UniquePath() =>
        Path.Combine(Path.GetTempPath(), "settings-" + Guid.NewGuid().ToString("N") + ".json");
}