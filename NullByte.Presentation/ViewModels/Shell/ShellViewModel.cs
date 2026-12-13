using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Workspace;
using System.ComponentModel;

namespace NullByte.ViewModels.Shell;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;
    private readonly IGameSession session;
    private readonly EditorViewModel? editor;
    private double resumeSpeedMultiplier;
    private StartupViewModel? startupViewModel;
    private object? currentViewModel;

    [ObservableProperty]
    public partial object? Current { get; set; }

    public event EventHandler? StartupCompleted;

    /// <summary>The persistent editor instance hosted by the shell.</summary>
    public EditorViewModel? Editor => editor;

    /// <summary>Whether the shell is currently displaying the full-window editor.</summary>
    public bool IsEditorActive => editor is not null && ReferenceEquals(currentViewModel, editor);

    public ShellViewModel(INavigationService navigation, ISettingsStore settingsStore, IGameSession session, EditorViewModel? editor = null)
    {
        this.navigation = navigation;
        this.session = session;
        this.editor = editor;
        if (this.editor is not null)
        {
            this.editor.ExitRequested += ShowWorkspace;
            this.editor.SettingsRequested += ShowSettings;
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

    private void ShowSettings() => navigation.NavigateTo<SettingsViewModel>();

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
            UnsubscribeFromWorkspace(previousWorkspace);

        if (currentViewModel is IDisposable disposable &&
            !ReferenceEquals(currentViewModel, navigation.CurrentViewModel) &&
            !ReferenceEquals(currentViewModel, editor))
            disposable.Dispose();

        currentViewModel = navigation.CurrentViewModel;
        Current = IsEditorActive ? null : currentViewModel;
        OnPropertyChanged(nameof(IsEditorActive));
        startupViewModel = Current as StartupViewModel;

        if (currentViewModel is WorkspaceViewModel workspace)
            SubscribeToWorkspace(workspace);

        if (startupViewModel is not null)
            startupViewModel.PropertyChanged += OnStartupViewModelPropertyChanged;
    }

    private void SubscribeToWorkspace(WorkspaceViewModel workspace)
    {
        workspace.EditorRequested += OnEditorRequested;
        workspace.EditorOpenRequested += OnEditorOpenRequested;
    }

    private void UnsubscribeFromWorkspace(WorkspaceViewModel workspace)
    {
        workspace.EditorRequested -= OnEditorRequested;
        workspace.EditorOpenRequested -= OnEditorOpenRequested;
    }

    private void OnEditorRequested() => navigation.NavigateTo<EditorViewModel>();

    private async void OnEditorOpenRequested(string path)
    {
        try
        {
            if (editor is not null && await editor.OpenFileAsync(path, createIfMissing: true))
                navigation.NavigateTo<EditorViewModel>();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not open editor file '{0}': {1}", path, exception);
        }
    }

    private void OnStartupViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StartupViewModel.IsComplete) || startupViewModel?.IsComplete != true)
            return;

        startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;
        StartupCompleted?.Invoke(this, EventArgs.Empty);
    }
}
