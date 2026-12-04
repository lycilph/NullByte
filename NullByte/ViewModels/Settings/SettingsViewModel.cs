using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Workspace;

namespace NullByte.ViewModels.Settings;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService themeService;
    private readonly ISettingsStore settingsStore;
    private readonly INavigationService navigation;

    public SettingsViewModel(
        IThemeService themeService,
        ISettingsStore settingsStore,
        INavigationService navigation)
    {
        this.themeService = themeService;
        this.settingsStore = settingsStore;
        this.navigation = navigation;
        SelectedTheme = themeService.CurrentTheme;
    }

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    [ObservableProperty]
    public partial AppTheme SelectedTheme { get; set; }

    [RelayCommand]
    private void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    partial void OnSelectedThemeChanged(AppTheme value)
    {
        themeService.Apply(value);

        try
        {
            settingsStore.Save(new AppSettings { Theme = value });
        }
        catch (Exception exception)
        {
            Trace.TraceError("Could not save application settings: {0}", exception);
        }
    }
}
