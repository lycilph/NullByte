using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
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
    private readonly GameClock gameClock;
    private bool isInitializing = true;

    public SettingsViewModel(
        IThemeService themeService,
        ISettingsStore settingsStore,
        INavigationService navigation,
        GameClock gameClock)
    {
        this.themeService = themeService;
        this.settingsStore = settingsStore;
        this.navigation = navigation;
        this.gameClock = gameClock;

        var settings = settingsStore.Load();
        ShowStartupAnimation = settings.ShowStartupAnimation;
        SelectedTheme = themeService.CurrentTheme;
        GameSpeedIndex = GetGameSpeedIndex(settings.GameSpeedMultiplier);
        isInitializing = false;

        gameClock.SetSpeedMultiplier(GameSpeedOptions.Multipliers[GameSpeedIndex]);
    }

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    public IReadOnlyList<string> GameSpeedLabels { get; } =
        ["0×", "¼×", "½×", "1×", "2×", "4×", "8×", "16×"];

    [ObservableProperty]
    public partial AppTheme SelectedTheme { get; set; }

    [ObservableProperty]
    public partial bool ShowStartupAnimation { get; set; }

    [ObservableProperty]
    public partial int GameSpeedIndex { get; set; }

    public string CurrentGameSpeed => GameSpeedLabels[GameSpeedIndex];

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

    partial void OnGameSpeedIndexChanged(int value)
    {
        if (value < 0 || value >= GameSpeedOptions.Multipliers.Count)
            return;

        OnPropertyChanged(nameof(CurrentGameSpeed));

        if (isInitializing)
            return;

        gameClock.SetSpeedMultiplier(GameSpeedOptions.Multipliers[value]);
        SaveSettings();
    }

    private static int GetGameSpeedIndex(double multiplier)
    {
        for (var index = 0; index < GameSpeedOptions.Multipliers.Count; index++)
        {
            if (Math.Abs(GameSpeedOptions.Multipliers[index] - multiplier) < 0.000001)
                return index;
        }

        return 3;
    }

    private void SaveSettings()
    {
        try
        {
            var settings = settingsStore.Load();
            settings.Theme = SelectedTheme;
            settings.ShowStartupAnimation = ShowStartupAnimation;
            settings.GameSpeedMultiplier = GameSpeedOptions.Multipliers[GameSpeedIndex];
            settingsStore.Save(settings);
        }
        catch (Exception exception)
        {
            Trace.TraceError("Could not save application settings: {0}", exception);
        }
    }
}
