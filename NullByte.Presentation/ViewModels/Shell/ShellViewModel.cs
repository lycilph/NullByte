using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Dialogue;
using NullByte.ViewModels.Editor;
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
    private object? returnViewModel;
    private readonly EditorWorkspaceViewModel? editor;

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
        DebugViewModel debug,
        EditorWorkspaceViewModel? editor = null)
    {
        this.navigation = navigation;
        this.session = session;
        Debug = debug ?? throw new ArgumentNullException(nameof(debug));
        this.editor = editor;
        if (this.editor is not null)
        {
            this.editor.NavigationRequested += OpenEditor;
            this.editor.ReturnRequested += ReturnFromTemporaryPage;
        }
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

    private void OpenSystemChannel() => NavigateTemporarilyTo<SystemChannelViewModel>();

    private void OpenEditor()
    {
        if (currentViewModel is EditorWorkspaceViewModel)
            return;

        NavigateTemporarilyTo<EditorWorkspaceViewModel>();
    }

    private void OpenNetworkMap()
    {
        if (currentViewModel is NetworkMapPageViewModel)
            return;

        NavigateTemporarilyTo<NetworkMapPageViewModel>();
    }

    private void NavigateTemporarilyTo<TViewModel>() where TViewModel : class
    {
        if (returnViewModel is not null || currentViewModel is null)
            return;

        returnViewModel = currentViewModel;
        navigation.NavigateTo<TViewModel>();
    }

    private void ReturnFromTemporaryPage()
    {
        if (returnViewModel is not { } origin)
            return;

        returnViewModel = null;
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
        {
            previousWorkspace.SystemRequested -= OpenSystemChannel;
            previousWorkspace.Menu.EditorRequested -= OpenEditor;
            previousWorkspace.NetworkMapRequested -= OpenNetworkMap;
        }
        if (currentViewModel is SystemChannelViewModel previousSystem)
            previousSystem.ReturnRequested -= ReturnFromTemporaryPage;
        if (currentViewModel is NetworkMapPageViewModel previousMap)
            previousMap.ReturnRequested -= ReturnFromTemporaryPage;

        // The Editor is an application-lifetime singleton owned by the DI container.
        // A page beneath a temporary full-window destination is retained until return.
        if (currentViewModel is IDisposable disposable
            && currentViewModel is not EditorWorkspaceViewModel
            && !ReferenceEquals(currentViewModel, navigation.CurrentViewModel)
            && !ReferenceEquals(currentViewModel, returnViewModel))
            disposable.Dispose();

        // If a temporary destination navigates somewhere else instead of returning,
        // abandon and dispose its suspended transient origin. A direct navigation back
        // to the origin also clears the temporary relationship without disposing it.
        if (returnViewModel is { } origin && !ReferenceEquals(currentViewModel, origin))
        {
            if (!ReferenceEquals(navigation.CurrentViewModel, origin)
                && origin is IDisposable originDisposable
                && origin is not EditorWorkspaceViewModel)
                originDisposable.Dispose();

            returnViewModel = null;
        }

        currentViewModel = navigation.CurrentViewModel;
        Current = currentViewModel;
        ToggleDebugPanelCommand.NotifyCanExecuteChanged();
        if (!CanToggleDebugPanel() && Debug.IsPanelVisible)
            Debug.IsPanelVisible = false;

        if (currentViewModel is WorkspaceViewModel workspace)
        {
            workspace.SystemRequested += OpenSystemChannel;
            workspace.Menu.EditorRequested += OpenEditor;
            workspace.NetworkMapRequested += OpenNetworkMap;
        }
        if (currentViewModel is SystemChannelViewModel system)
            system.ReturnRequested += ReturnFromTemporaryPage;
        if (currentViewModel is NetworkMapPageViewModel map)
            map.ReturnRequested += ReturnFromTemporaryPage;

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
