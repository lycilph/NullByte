using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Dialogue;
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
    private object? suspendedViewModel;

    [ObservableProperty]
    public partial object? Current { get; set; }

    /// <summary>The shell-hosted debug panel state (single instance for the whole application).</summary>
    public DebugViewModel Debug { get; }

    public event EventHandler? StartupCompleted;

    private bool CanToggleDebugPanel() => Current is IDebugPanelHost;

    [RelayCommand(CanExecute = nameof(CanToggleDebugPanel))]
    private void ToggleDebugPanel()
    {
        if (!CanToggleDebugPanel())
            return;
        Debug.TogglePanelCommand.Execute(null);
    }

    public ShellViewModel(
        INavigationService navigation,
        ISettingsStore settingsStore,
        IGameSession session,
        DebugViewModel debug)
    {
        this.navigation = navigation;
        this.session = session;
        Debug = debug ?? throw new ArgumentNullException(nameof(debug));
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

    private void OpenSystemChannel()
    {
        if (suspendedViewModel is not null || currentViewModel is null)
            return;

        suspendedViewModel = currentViewModel;
        navigation.NavigateTo<SystemChannelViewModel>();
    }

    private void ReturnFromSystemChannel()
    {
        if (suspendedViewModel is not { } origin)
            return;

        suspendedViewModel = null;
        navigation.NavigateTo(origin);
    }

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

        if (currentViewModel is WorkspaceViewModel previousWorkspace)
            previousWorkspace.SystemRequested -= OpenSystemChannel;
        if (currentViewModel is SystemChannelViewModel previousSystem)
            previousSystem.ReturnRequested -= ReturnFromSystemChannel;

        // The editor workspace is an application-lifetime singleton owned by the DI
        // container. A workspace suspended beneath SYSTEM must also retain its state.
        if (currentViewModel is IDisposable disposable
            && currentViewModel is not NullByte.ViewModels.Editor.EditorWorkspaceViewModel
            && !ReferenceEquals(currentViewModel, navigation.CurrentViewModel)
            && !ReferenceEquals(currentViewModel, suspendedViewModel))
            disposable.Dispose();

        currentViewModel = navigation.CurrentViewModel;
        Current = currentViewModel;
        ToggleDebugPanelCommand.NotifyCanExecuteChanged();
        if (!CanToggleDebugPanel() && Debug.IsPanelVisible)
            Debug.IsPanelVisible = false;

        if (currentViewModel is WorkspaceViewModel workspace)
            workspace.SystemRequested += OpenSystemChannel;
        if (currentViewModel is SystemChannelViewModel system)
            system.ReturnRequested += ReturnFromSystemChannel;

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
