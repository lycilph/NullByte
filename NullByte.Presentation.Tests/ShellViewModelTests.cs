using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests;

public sealed class ShellViewModelTests
{
    [Fact]
    public async Task Constructor_WhenStartupAnimationEnabled_ShowsStartupBeforeWorkspace()
    {
        var startupViewModel = new StartupViewModel();
        var navigation = new FakeNavigationService(startupViewModel);
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: true), CreateSession(), CreateDebugViewModel());
        var startupCompletedCount = 0;
        shell.StartupCompleted += (_, _) => startupCompletedCount++;

        Assert.Same(startupViewModel, shell.Current);
        Assert.Equal(new[] { typeof(StartupViewModel) }, navigation.NavigatedViewModels);

        await startupViewModel.RunAsync(_ => Task.CompletedTask);

        Assert.Equal(1, startupCompletedCount);
        Assert.Equal(new[] { typeof(StartupViewModel) }, navigation.NavigatedViewModels);

        shell.ShowWorkspace();

        Assert.Equal(
            new[] { typeof(StartupViewModel), typeof(WorkspaceViewModel) },
            navigation.NavigatedViewModels);
    }

    [Fact]
    public async Task NavigatingToStartupAfterConstruction_RaisesStartupCompleted()
    {
        var startupViewModel = new StartupViewModel();
        var navigation = new FakeNavigationService(startupViewModel);
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false), CreateSession(), CreateDebugViewModel());
        var startupCompletedCount = 0;
        shell.StartupCompleted += (_, _) => startupCompletedCount++;

        navigation.NavigateTo<StartupViewModel>();
        await startupViewModel.RunAsync(_ => Task.CompletedTask);

        Assert.Same(startupViewModel, shell.Current);
        Assert.Equal(1, startupCompletedCount);
    }

    [Fact]
    public void Constructor_WhenStartupAnimationDisabled_ShowsWorkspaceImmediately()
    {
        var navigation = new FakeNavigationService(new StartupViewModel());

        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false), CreateSession(), CreateDebugViewModel());

        Assert.IsNotType<StartupViewModel>(shell.Current);
        Assert.Equal(new[] { typeof(WorkspaceViewModel) }, navigation.NavigatedViewModels);
    }

    [Fact]
    public void NavigatingAwayFromTransientViewModel_DisposesPreviousViewModel()
    {
        var navigation = new FakeNavigationService(new StartupViewModel());
        var shell = new ShellViewModel(
            navigation,
            new FakeSettingsStore(showStartupAnimation: false),
            CreateSession(), CreateDebugViewModel());
        var disposable = new TrackingDisposable();
        navigation.NextViewModel = disposable;

        navigation.NavigateTo<WorkspaceViewModel>();
        navigation.NavigateTo<StartupViewModel>();

        Assert.True(disposable.IsDisposed);
        Assert.IsType<StartupViewModel>(shell.Current);
    }

    [Fact]
    public void TogglePauseCommand_TogglesBetweenZeroAndPreviousSpeed()
    {
        var clock = new GameClock();
        clock.SetSpeedMultiplier(4);
        var session = CreateSession(clock);
        var shell = new ShellViewModel(
            new FakeNavigationService(new StartupViewModel()),
            new FakeSettingsStore(showStartupAnimation: false),
            session, CreateDebugViewModel());

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(0, clock.SpeedMultiplier);

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(4, clock.SpeedMultiplier);
    }

    [Fact]
    public void TogglePauseCommand_WhenInitiallyPaused_ResumesSavedSpeed()
    {
        var clock = new GameClock();
        clock.SetSpeedMultiplier(0);
        var session = CreateSession(clock);
        var shell = new ShellViewModel(
            new FakeNavigationService(new StartupViewModel()),
            new FakeSettingsStore(showStartupAnimation: false, gameSpeedMultiplier: 8),
            session, CreateDebugViewModel());

        shell.TogglePauseCommand.Execute(null);

        Assert.Equal(8, clock.SpeedMultiplier);
    }

    [Fact]
    public async Task TogglePauseCommand_AfterSessionReplacement_UsesReplacementClock()
    {
        var originalClock = new GameClock();
        var session = CreateSession(originalClock);
        var shell = new ShellViewModel(
            new FakeNavigationService(new StartupViewModel()),
            new FakeSettingsStore(showStartupAnimation: false),
            session, CreateDebugViewModel());
        var replacementClock = new GameClock();
        replacementClock.SetSpeedMultiplier(2);

        await session.ReplaceAsync(new FakeGame(replacementClock));

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(0, replacementClock.SpeedMultiplier);

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(2, replacementClock.SpeedMultiplier);
    }

    [Fact]
    public void ToggleDebugPanel_WhenOnStartupPage_CannotToggle()
    {
        var navigation = new FakeNavigationService(new StartupViewModel());
        var shell = new ShellViewModel(
            navigation,
            new FakeSettingsStore(showStartupAnimation: true),
            CreateSession(),
            CreateDebugViewModel());

        Assert.False(shell.ToggleDebugPanelCommand.CanExecute(null));
        shell.ToggleDebugPanelCommand.Execute(null);
        Assert.False(shell.Debug.IsPanelVisible);
    }

    [Fact]
    public void ToggleDebugPanel_WhenOnDebugHostPage_TogglesPanel()
    {
        var navigation = new FakeNavigationService(new StartupViewModel())
        {
            NextViewModel = new FakeDebugHostPage(),
        };
        var shell = new ShellViewModel(
            navigation,
            new FakeSettingsStore(showStartupAnimation: false),
            CreateSession(),
            CreateDebugViewModel());
        navigation.NavigateTo<WorkspaceViewModel>();

        Assert.True(shell.ToggleDebugPanelCommand.CanExecute(null));
        shell.ToggleDebugPanelCommand.Execute(null);
        Assert.True(shell.Debug.IsPanelVisible);

        shell.ToggleDebugPanelCommand.Execute(null);
        Assert.False(shell.Debug.IsPanelVisible);
    }

    [Fact]
    public void NavigatingToNonHostPage_HidesOpenDebugPanel()
    {
        var navigation = new FakeNavigationService(new StartupViewModel())
        {
            NextViewModel = new FakeDebugHostPage(),
        };
        var shell = new ShellViewModel(
            navigation,
            new FakeSettingsStore(showStartupAnimation: false),
            CreateSession(),
            CreateDebugViewModel());
        navigation.NavigateTo<WorkspaceViewModel>();
        shell.ToggleDebugPanelCommand.Execute(null);
        Assert.True(shell.Debug.IsPanelVisible);

        navigation.NextViewModel = new object();
        navigation.NavigateTo<WorkspaceViewModel>();

        Assert.False(shell.Debug.IsPanelVisible);
        Assert.False(shell.ToggleDebugPanelCommand.CanExecute(null));
    }

    private static DebugViewModel CreateDebugViewModel() =>
        new(
            CreateSession(),
            new FakeNavigationService(new StartupViewModel()));

    private sealed class FakeDebugHostPage : IDebugPanelHost
    {
    }

    private static IGameSession CreateSession(GameClock? clock = null) =>
        new GameSession(new FakeGame(clock ?? new GameClock()));

    private sealed class FakeGame(GameClock clock) : IGame
    {
        public GameDynamicView Current { get; } = new(0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
        public IObservable<GameDynamicView> Views => Observable.Empty<GameDynamicView>();
        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = clock;
        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TrackingDisposable : IDisposable
    {
        public bool IsDisposed { get; private set; }
        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeNavigationService(StartupViewModel startupViewModel) : INavigationService
    {
        public object? NextViewModel { get; set; }
        public object? CurrentViewModel { get; private set; }
        public List<Type> NavigatedViewModels { get; } = [];
        public event EventHandler? CurrentViewModelChanged;

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
            NavigatedViewModels.Add(typeof(TViewModel));
            CurrentViewModel = typeof(TViewModel) == typeof(StartupViewModel)
                ? startupViewModel
                : NextViewModel ?? new object();
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }

        public void NavigateTo(object viewModel)
        {
            CurrentViewModel = viewModel;
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeSettingsStore(bool showStartupAnimation, double gameSpeedMultiplier = 1) : ISettingsStore
    {
        public AppSettings Load() => new() { ShowStartupAnimation = showStartupAnimation, GameSpeedMultiplier = gameSpeedMultiplier };
        public void Save(AppSettings settings) { }
    }
}
