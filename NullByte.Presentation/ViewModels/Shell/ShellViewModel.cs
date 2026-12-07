using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using System.ComponentModel;

namespace NullByte.ViewModels.Shell;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;
    private readonly GameClock gameClock;
    private double resumeSpeedMultiplier;
    private StartupViewModel? startupViewModel;

    [ObservableProperty]
    public partial object? Current { get; set; }

    public event EventHandler? StartupCompleted;

    public ShellViewModel(INavigationService navigation, ISettingsStore settingsStore, GameClock gameClock)
    {
        this.navigation = navigation;
        this.gameClock = gameClock;
        var settings = settingsStore.Load();
        resumeSpeedMultiplier = gameClock.SpeedMultiplier > 0
            ? gameClock.SpeedMultiplier
            : settings.GameSpeedMultiplier > 0
                ? settings.GameSpeedMultiplier
                : 1.0;
        this.navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;

        if (settings.ShowStartupAnimation)
            this.navigation.NavigateTo<StartupViewModel>();
        else
            this.navigation.NavigateTo<WorkspaceViewModel>();
    }

    public void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    [RelayCommand]
    private void TogglePause()
    {
        if (gameClock.SpeedMultiplier > 0)
        {
            resumeSpeedMultiplier = gameClock.SpeedMultiplier;
            gameClock.SetSpeedMultiplier(0);
            return;
        }

        gameClock.SetSpeedMultiplier(resumeSpeedMultiplier);
    }

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        if (startupViewModel is not null)
            startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;

        Current = navigation.CurrentViewModel;
        startupViewModel = Current as StartupViewModel;

        if (startupViewModel is not null)
            startupViewModel.PropertyChanged += OnStartupViewModelPropertyChanged;
    }

    private void OnStartupViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StartupViewModel.IsComplete) || startupViewModel?.IsComplete != true)
            return;

        startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;
        StartupCompleted?.Invoke(this, EventArgs.Empty);
    }
}
