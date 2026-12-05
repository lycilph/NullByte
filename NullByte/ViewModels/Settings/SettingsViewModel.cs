using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Workspace;
using System.Diagnostics;

namespace NullByte.ViewModels.Settings;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService themeService;
    private readonly ISettingsStore settingsStore;
    private readonly INavigationService navigation;
    private bool isInitializing = true;

    public SettingsViewModel(
        IThemeService themeService,
        ISettingsStore settingsStore,
        INavigationService navigation)
    {
        this.themeService = themeService;
        this.settingsStore = settingsStore;
        this.navigation = navigation;

        var settings = settingsStore.Load();
        ShowStartupAnimation = settings.ShowStartupAnimation;
        SelectedTheme = themeService.CurrentTheme;
        isInitializing = false;
    }

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    [ObservableProperty]
    public partial AppTheme SelectedTheme { get; set; }

    [ObservableProperty]
    public partial bool ShowStartupAnimation { get; set; }

    [RelayCommand]
    private void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    partial void OnSelectedThemeChanged(AppTheme value)
    {
        if (isInitializing)
            return;

        themeService.Apply(value);
        SaveSettings();
    }

    partial void OnShowStartupAnimationChanged(bool value)
    {
        if (!isInitializing)
            SaveSettings();
    }

    private void SaveSettings()
    {
        try
        {
            var settings = settingsStore.Load();
            settings.Theme = SelectedTheme;
            settings.ShowStartupAnimation = ShowStartupAnimation;
            settingsStore.Save(settings);
        }
        catch (Exception exception)
        {
            Trace.TraceError("Could not save application settings: {0}", exception);
        }
    }
}
