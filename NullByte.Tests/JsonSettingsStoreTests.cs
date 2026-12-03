using System.IO;
using NullByte.Services;
using NullByte.Tests.Infrastructure;

namespace NullByte.Tests;

public sealed class JsonSettingsStoreTests
{
    [Fact]
    public void Load_FileDoesNotExist_ReturnsDarkThemeByDefault()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        var settings = store.Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
    }

    [Fact]
    public void SaveThenLoad_SelectedThemeIsLight_PreservesSelectedTheme()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        store.Save(new AppSettings { Theme = AppTheme.Light });

        Assert.Equal(AppTheme.Light, store.Load().Theme);
    }

    [Fact]
    public void Load_FileContainsInvalidJson_ReturnsDarkThemeByDefault()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(directory.Path);
        File.WriteAllText(path, "{ not valid json");

        var store = new JsonSettingsStore(path);

        Assert.Equal(AppTheme.Dark, store.Load().Theme);
    }
}
