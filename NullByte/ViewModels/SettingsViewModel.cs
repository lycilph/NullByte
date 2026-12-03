using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Services;

namespace NullByte.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService themeService;
    private readonly ISettingsStore settingsStore;

    public SettingsViewModel(IThemeService themeService, ISettingsStore settingsStore)
    {
        this.themeService = themeService;
        this.settingsStore = settingsStore;
        SelectedTheme = themeService.CurrentTheme;
    }

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    [ObservableProperty]
    private AppTheme selectedTheme;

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
