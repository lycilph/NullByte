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
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: true), CreateSession());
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
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false), CreateSession());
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

        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false), CreateSession());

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
            CreateSession());
        var disposable = new TrackingDisposable();
        navigation.NextViewModel = disposable;

        navigation.NavigateTo<WorkspaceViewModel>();
        navigation.NavigateTo<StartupViewModel>();

        Assert.True(disposable.IsDisposed);
        Assert.IsType<StartupViewModel>(shell.Current);
    }

    [Fact]
    public void EditorExitRequested_NavigatesBackToWorkspace()
    {
        var navigation = new FakeNavigationService(new StartupViewModel());
        var editor = new EditorViewModel(new FakeUserDialogService());
        var shell = new ShellViewModel(
            navigation,
            new FakeSettingsStore(showStartupAnimation: false),
            CreateSession(),
            editor);

        navigation.NextViewModel = editor;
        navigation.NavigateTo<EditorViewModel>();

        Assert.True(shell.IsEditorActive);
        Assert.Null(shell.Current);

        navigation.NextViewModel = new object();
        editor.ExitEditorCommand.Execute(null);

        Assert.Equal(typeof(WorkspaceViewModel), navigation.NavigatedViewModels[^1]);
        Assert.False(shell.IsEditorActive);
        Assert.NotNull(shell.Current);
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
            session);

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
            session);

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
            session);
        var replacementClock = new GameClock();
        replacementClock.SetSpeedMultiplier(2);

        await session.ReplaceAsync(new FakeGame(replacementClock));

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(0, replacementClock.SpeedMultiplier);

        shell.TogglePauseCommand.Execute(null);
        Assert.Equal(2, replacementClock.SpeedMultiplier);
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

    private sealed class FakeUserDialogService : IUserDialogService
    {
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);
        public Task ShowInformationAsync(string title, string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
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
    }

    private sealed class FakeSettingsStore(bool showStartupAnimation, double gameSpeedMultiplier = 1) : ISettingsStore
    {
        public AppSettings Load() => new() { ShowStartupAnimation = showStartupAnimation, GameSpeedMultiplier = gameSpeedMultiplier };
        public void Save(AppSettings settings) { }
    }
}
