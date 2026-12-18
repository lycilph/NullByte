using NullByte.Presentation.Services;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests;

public sealed class JsonSettingsStoreTests
{
    [Fact]
    public void Load_FileDoesNotExist_ReturnsDarkThemeAndEnablesStartupAnimationByDefault()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        var settings = store.Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.True(settings.ShowStartupAnimation);
        Assert.True(settings.EnablePeriodicAutosave);
        Assert.True(settings.SaveAndRestoreOnStartupShutdown);
        Assert.False(settings.StartExternalIntegrationOnStartup);
    }

    [Fact]
    public void Load_ExistingSettingsWithoutAutosaveProperties_UsesEnabledDefaults()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(directory.Path);
        File.WriteAllText(path, """{"ShowStartupAnimation":false,"GameSpeedMultiplier":2}""");
        var store = new JsonSettingsStore(path);

        var settings = store.Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.False(settings.ShowStartupAnimation);
        Assert.True(settings.EnablePeriodicAutosave);
        Assert.True(settings.SaveAndRestoreOnStartupShutdown);
        Assert.False(settings.StartExternalIntegrationOnStartup);
    }

    [Fact]
    public void SaveThenLoad_SelectedThemeAndStartupPreference_PreservesBothSettings()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        store.Save(new AppSettings
        {
            Theme = AppTheme.Light,
            ShowStartupAnimation = false
        });

        var settings = store.Load();
        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.False(settings.ShowStartupAnimation);
    }

    [Fact]
    public void SaveThenLoad_ExternalIntegrationStartupPreference_PreservesSetting()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        store.Save(new AppSettings { StartExternalIntegrationOnStartup = true });

        Assert.True(store.Load().StartExternalIntegrationOnStartup);
    }

    [Fact]
    public void Load_FileContainsInvalidJson_ReturnsDefaultSettings()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(directory.Path);
        File.WriteAllText(path, "{ not valid json");

        var store = new JsonSettingsStore(path);

        var settings = store.Load();
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.True(settings.ShowStartupAnimation);
    }
}
