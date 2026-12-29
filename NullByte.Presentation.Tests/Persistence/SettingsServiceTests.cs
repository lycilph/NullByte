using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class SettingsServiceTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void DefaultFilePath_UsesLocalAppDataNullByteSettingsJson()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "settings.json");

        Assert.Equal(expected, SettingsService.DefaultFilePath);
    }

    [Fact]
    public void Load_WithMissingFile_ReturnsSafeClassicDefault()
    {
        using var directory = new TemporaryDirectory();
        var service = new SettingsService(Path.Combine(directory.Path, "missing", "settings.json"));

        var settings = service.Load();

        Assert.Equal(InterfaceKinds.Classic, settings.Interface);
        Assert.True(settings.AutosaveEnabled);
        Assert.True(settings.SaveOnCloseAndLoadOnStart);
        Assert.False(settings.SkipStartupAnimation);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"interface":"unknown"}""")]
    [InlineData("""{"interface":null}""")]
    public void Load_WithInvalidOrMissingInterfaceValue_DefaultsToClassic(string json)
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, json);
        var service = new SettingsService(path);

        var settings = service.Load();

        Assert.Equal(InterfaceKinds.Classic, settings.Interface);
    }

    [Fact]
    public void Load_WithDirectoryAtSettingsPath_DefaultsToClassic()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(path);
        var service = new SettingsService(path);

        var settings = service.Load();

        Assert.Equal(InterfaceKinds.Classic, settings.Interface);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsPreferenceWithAtomicWriteAndNoTemporaryFiles()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(path);

        service.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });

        Assert.Equal(InterfaceKinds.Enhanced, service.Load().Interface);
        var json = await File.ReadAllTextAsync(path, TestCancellation);
        Assert.Contains("\"interface\": \"enhanced\"", json, StringComparison.Ordinal);
        Assert.Equal(["settings.json"], Directory.GetFiles(directory.Path).Select(Path.GetFileName));

        service.Save(new PresentationSettings { Interface = "invalid" });
        Assert.Equal(InterfaceKinds.Classic, service.Load().Interface);
        Assert.Equal(["settings.json"], Directory.GetFiles(directory.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void Load_WithExistingInterfaceOnlyFile_DefaultsAutosaveOptionsToEnabled()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, """{"interface":"enhanced"}""");
        var service = new SettingsService(path);

        var settings = service.Load();

        Assert.Equal(InterfaceKinds.Enhanced, settings.Interface);
        Assert.True(settings.AutosaveEnabled);
        Assert.True(settings.SaveOnCloseAndLoadOnStart);
        Assert.False(settings.SkipStartupAnimation);
    }

    [Fact]
    public void Update_PreservesOtherPreferencesAndWritesAllFields()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(path);
        service.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            AutosaveEnabled = true,
            SaveOnCloseAndLoadOnStart = true
        });

        var updated = service.Update(current => current with { AutosaveEnabled = false });

        Assert.False(updated.AutosaveEnabled);
        Assert.True(updated.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, updated.Interface);
        var reloaded = service.Load();
        Assert.Equal(InterfaceKinds.Enhanced, reloaded.Interface);
        Assert.False(reloaded.AutosaveEnabled);
        Assert.True(reloaded.SaveOnCloseAndLoadOnStart);

        var second = service.Update(current => current with { SaveOnCloseAndLoadOnStart = false });

        Assert.False(second.AutosaveEnabled);
        Assert.False(second.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, service.Load().Interface);
    }

    [Fact]
    public async Task SetAutosaveEnabledAsync_PersistsAndRaisesChangedWithoutChangingCombinedOrInterface()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(path);
        service.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var changes = 0;
        service.Changed += () => changes++;

        await service.SetAutosaveEnabledAsync(false);

        Assert.False(service.AutosaveEnabled);
        Assert.True(service.SaveOnCloseAndLoadOnStart);
        Assert.Equal(1, changes);
        Assert.False(service.Load().AutosaveEnabled);
        var reloaded = new SettingsService(path).Load();
        Assert.Equal(InterfaceKinds.Enhanced, reloaded.Interface);
        Assert.True(reloaded.SaveOnCloseAndLoadOnStart);

        await service.SetSaveOnCloseAndLoadOnStartAsync(false);

        Assert.False(service.SaveOnCloseAndLoadOnStart);
        Assert.False(service.AutosaveEnabled);
        Assert.Equal(2, changes);
        var reloadedBoth = new SettingsService(path).Load();
        Assert.False(reloadedBoth.AutosaveEnabled);
        Assert.False(reloadedBoth.SaveOnCloseAndLoadOnStart);
    }

    [Fact]
    public async Task SetSkipStartupAnimationAsync_PersistsWithoutChangingOtherSettings()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(path);
        service.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        var changes = 0;
        service.Changed += () => changes++;

        await service.SetSkipStartupAnimationAsync(true);

        Assert.True(service.SkipStartupAnimation);
        Assert.False(service.AutosaveEnabled);
        Assert.False(service.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, service.Load().Interface);
        Assert.Equal(1, changes);
        var reloaded = new SettingsService(path).Load();
        Assert.True(reloaded.SkipStartupAnimation);
        Assert.False(reloaded.AutosaveEnabled);
        Assert.False(reloaded.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, reloaded.Interface);

        await service.SetSkipStartupAnimationAsync(false);

        Assert.False(new SettingsService(path).Load().SkipStartupAnimation);
    }

    [Fact]
    public async Task Setter_WhenPersistFails_ThrowsAndKeepsPreviousValue()
    {
        using var directory = new TemporaryDirectory();
        var blocked = Path.Combine(directory.Path, "blocked");
        await File.WriteAllTextAsync(blocked, "occupied", TestCancellation);
        var service = new SettingsService(Path.Combine(blocked, "settings.json"));

        await Assert.ThrowsAsync<IOException>(() => service.SetAutosaveEnabledAsync(false));

        Assert.True(service.AutosaveEnabled);
        Assert.True(service.SaveOnCloseAndLoadOnStart);
    }

    [Fact]
    public async Task AsyncSetters_PreserveEarlierQueuedUpdate()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var service = new SettingsService(path);

        await Task.WhenAll(
            service.SetAutosaveEnabledAsync(false),
            service.SetSaveOnCloseAndLoadOnStartAsync(false));

        var reloaded = new SettingsService(path).Load();
        Assert.False(reloaded.AutosaveEnabled);
        Assert.False(reloaded.SaveOnCloseAndLoadOnStart);
    }
}
