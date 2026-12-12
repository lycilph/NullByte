using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using System.ComponentModel;

namespace NullByte.ViewModels.Shell;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;
    private readonly IGameSession session;
    private double resumeSpeedMultiplier;
    private StartupViewModel? startupViewModel;
    private object? currentViewModel;

    [ObservableProperty]
    public partial object? Current { get; set; }

    public event EventHandler? StartupCompleted;

    public ShellViewModel(INavigationService navigation, ISettingsStore settingsStore, IGameSession session)
    {
        this.navigation = navigation;
        this.session = session;
        var settings = settingsStore.Load();
        resumeSpeedMultiplier = session.Current.Clock.SpeedMultiplier > 0
            ? session.Current.Clock.SpeedMultiplier
            : settings.GameSpeedMultiplier > 0
                ? settings.GameSpeedMultiplier
                : 1.0;
        this.navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;
        session.Changed += OnSessionChanged;

        if (settings.ShowStartupAnimation)
            this.navigation.NavigateTo<StartupViewModel>();
        else
            this.navigation.NavigateTo<WorkspaceViewModel>();
    }

    public void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    [RelayCommand]
    private void TogglePause()
    {
        var gameClock = session.Current.Clock;
        if (gameClock.SpeedMultiplier > 0)
        {
            resumeSpeedMultiplier = gameClock.SpeedMultiplier;
            gameClock.SetSpeedMultiplier(0);
            return;
        }

        gameClock.SetSpeedMultiplier(resumeSpeedMultiplier);
    }

    private void OnSessionChanged(IGame game)
    {
        if (game.Clock.SpeedMultiplier > 0)
            resumeSpeedMultiplier = game.Clock.SpeedMultiplier;
    }

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        if (startupViewModel is not null)
            startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;

        // The editor workspace is an application-lifetime singleton owned by the DI
        // container; navigating away from it must not dispose its open documents.
        if (currentViewModel is IDisposable disposable
            && currentViewModel is not NullByte.ViewModels.Editor.EditorWorkspaceViewModel
            && !ReferenceEquals(currentViewModel, navigation.CurrentViewModel))
            disposable.Dispose();

        currentViewModel = navigation.CurrentViewModel;
        Current = currentViewModel;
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
