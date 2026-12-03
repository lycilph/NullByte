using System.IO;
using NullByte.Services;

namespace NullByte.Tests;

public sealed class JsonSettingsStoreTests
{
    [Fact]
    public void Load_WhenFileDoesNotExist_ReturnsDarkThemeByDefault()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        var settings = store.Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
    }

    [Fact]
    public void Save_ThenLoad_PreservesSelectedTheme()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

        store.Save(new AppSettings { Theme = AppTheme.Light });

        Assert.Equal(AppTheme.Light, store.Load().Theme);
    }

    [Fact]
    public void Load_WhenFileContainsInvalidJson_ReturnsDarkThemeByDefault()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(directory.Path);
        File.WriteAllText(path, "{ not valid json");

        var store = new JsonSettingsStore(path);

        Assert.Equal(AppTheme.Dark, store.Load().Theme);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "NullByte.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
