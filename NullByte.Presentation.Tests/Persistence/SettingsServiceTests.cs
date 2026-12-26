using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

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
}
