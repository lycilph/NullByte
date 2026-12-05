using NullByte.Navigation;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Services;
using NullByte.ViewModels.Settings;
using System.IO;

namespace NullByte.Presentation.Tests;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void ShowStartupAnimationChanged_UpdatesPreferenceWithoutOverwritingTheme()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings
        {
            Theme = AppTheme.Light,
            ShowStartupAnimation = true
        });
        var themeService = new FakeThemeService(AppTheme.Light);
        var viewModel = new SettingsViewModel(themeService, store, new FakeNavigationService());

        viewModel.ShowStartupAnimation = false;

        var savedSettings = store.Load();
        Assert.False(savedSettings.ShowStartupAnimation);
        Assert.Equal(AppTheme.Light, savedSettings.Theme);
    }

    [Fact]
    public void SelectedThemeChanged_PreservesStartupPreference()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings
        {
            Theme = AppTheme.Dark,
            ShowStartupAnimation = false
        });
        var themeService = new FakeThemeService(AppTheme.Dark);
        var viewModel = new SettingsViewModel(themeService, store, new FakeNavigationService());

        viewModel.SelectedTheme = AppTheme.Light;

        var savedSettings = store.Load();
        Assert.Equal(AppTheme.Light, savedSettings.Theme);
        Assert.False(savedSettings.ShowStartupAnimation);
        Assert.Equal(AppTheme.Light, themeService.CurrentTheme);
    }

    private sealed class FakeThemeService(AppTheme currentTheme) : IThemeService
    {
        public AppTheme CurrentTheme { get; private set; } = currentTheme;

        public void Apply(AppTheme theme) => CurrentTheme = theme;
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public object? CurrentViewModel => null;

        public event EventHandler? CurrentViewModelChanged
        {
            add { }
            remove { }
        }

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
        }
    }
}
