using NullByte.Core.GameRuntime;
using NullByte.Core.Integrations;
using NullByte.Core.Persistence.Contracts;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.ViewModels.Settings;
using System.IO;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void ShowStartupAnimationChanged_UpdatesPreferenceWithoutOverwritingTheme()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings
        {
            Theme = AppTheme.Light,
            ShowStartupAnimation = true
        });
        var themeService = new FakeThemeService(AppTheme.Light);
        var viewModel = CreateViewModel(themeService, store, CreateSession());

        viewModel.ShowStartupAnimation = false;

        var savedSettings = store.Load();
        Assert.False(savedSettings.ShowStartupAnimation);
        Assert.Equal(AppTheme.Light, savedSettings.Theme);
        Assert.Equal(1.0, savedSettings.GameSpeedMultiplier);
    }

    [Fact]
    public void AutosaveSettingsChanged_PersistIndependentlyWithoutOverwritingOtherPreferences()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings
        {
            Theme = AppTheme.Light,
            ShowStartupAnimation = false,
            EnablePeriodicAutosave = true,
            SaveAndRestoreOnStartupShutdown = true
        });
        var autosave = new FakeAutosaveStatus();
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Light), store, CreateSession(), autosave: autosave);

        viewModel.EnablePeriodicAutosave = false;
        Assert.False(autosave.PeriodicEnabled);
        Assert.True(autosave.ShutdownSaveEnabled);

        var periodicDisabled = store.Load();
        Assert.False(periodicDisabled.EnablePeriodicAutosave);
        Assert.True(periodicDisabled.SaveAndRestoreOnStartupShutdown);
        Assert.Equal(AppTheme.Light, periodicDisabled.Theme);
        Assert.False(periodicDisabled.ShowStartupAnimation);

        viewModel.SaveAndRestoreOnStartupShutdown = false;
        Assert.False(autosave.PeriodicEnabled);
        Assert.False(autosave.ShutdownSaveEnabled);

        var bothDisabled = store.Load();
        Assert.False(bothDisabled.EnablePeriodicAutosave);
        Assert.False(bothDisabled.SaveAndRestoreOnStartupShutdown);
        Assert.Equal(AppTheme.Light, bothDisabled.Theme);
    }

    [Fact]
    public void Constructor_LoadsSavedExternalIntegrationStartupPreference()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings { StartExternalIntegrationOnStartup = true });

        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, CreateSession());

        Assert.True(viewModel.StartExternalIntegrationOnStartup);
    }

    [Fact]
    public void StartExternalIntegrationOnStartupChanged_PersistsPreferenceWithoutOverwritingOtherSettings()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings { Theme = AppTheme.Light, ShowStartupAnimation = false });
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Light), store, CreateSession());

        viewModel.StartExternalIntegrationOnStartup = true;

        var savedSettings = store.Load();
        Assert.True(savedSettings.StartExternalIntegrationOnStartup);
        Assert.Equal(AppTheme.Light, savedSettings.Theme);
        Assert.False(savedSettings.ShowStartupAnimation);
    }

    [Fact]
    public void Constructor_LoadsSavedGameSpeedWithoutOverridingActiveSession()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings { GameSpeedMultiplier = 4 });
        var clock = new GameClock();
        var session = CreateSession(clock);

        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, session);

        Assert.Equal(1.0, clock.SpeedMultiplier);
        Assert.Equal(3, viewModel.GameSpeedIndex);
        Assert.Equal("1×", viewModel.CurrentGameSpeed);
        Assert.Equal(4.0, store.Load().GameSpeedMultiplier);
    }

    [Fact]
    public void GameSpeedIndexChanged_AppliesAndPersistsMultiplier()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var clock = new GameClock();
        var session = CreateSession(clock);
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, session);

        viewModel.GameSpeedIndex = 6;

        Assert.Equal(8.0, clock.SpeedMultiplier);
        Assert.Equal("8×", viewModel.CurrentGameSpeed);
        Assert.Equal(8.0, store.Load().GameSpeedMultiplier);
    }

    [Fact]
    public void SelectedThemeChanged_PreservesStartupPreference()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        store.Save(new AppSettings
        {
            Theme = AppTheme.Dark,
            ShowStartupAnimation = false
        });
        var themeService = new FakeThemeService(AppTheme.Dark);
        var viewModel = CreateViewModel(themeService, store, CreateSession());

        viewModel.SelectedTheme = AppTheme.Light;

        var savedSettings = store.Load();
        Assert.Equal(AppTheme.Light, savedSettings.Theme);
        Assert.False(savedSettings.ShowStartupAnimation);
        Assert.Equal(1.0, savedSettings.GameSpeedMultiplier);
        Assert.Equal(AppTheme.Light, themeService.CurrentTheme);
    }

    [Fact]
    public async Task RefreshSaveSlots_CompletesAndReplacesWorkingStatus()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, CreateSession());

        await viewModel.RefreshSaveSlotsCommand.ExecuteAsync(null);

        Assert.Equal("Save list refreshed.", viewModel.SaveStatusMessage);
        Assert.False(viewModel.IsSaveOperationInProgress);
        Assert.True(viewModel.CanRefreshSaveSlots);
    }

    [Fact]
    public async Task SaveGame_WhenSlotAlreadyExistsAndOverwriteIsDeclined_DoesNotSave()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator
        {
            Slots = [new GameSaveSlotInfo("existing", DateTimeOffset.UtcNow, TimeSpan.Zero, false)]
        };
        var dialogs = new FakeUserDialogService { ConfirmationResult = false };
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator,
            dialogs);
        viewModel.SaveSlotName = "existing";

        await viewModel.SaveGameCommand.ExecuteAsync(null);

        Assert.Equal(0, coordinator.SaveCount);
        Assert.Equal("Overwrite save", dialogs.LastConfirmationTitle);
        Assert.Contains("previous version will be kept as a backup", dialogs.LastConfirmationMessage);
        Assert.False(viewModel.IsSaveOperationInProgress);
    }

    [Fact]
    public async Task SaveGame_WhenSlotDoesNotExist_DoesNotAskForOverwriteConfirmation()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var dialogs = new FakeUserDialogService();
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator,
            dialogs);
        viewModel.SaveSlotName = "new-save";

        await viewModel.SaveGameCommand.ExecuteAsync(null);

        Assert.Equal(1, coordinator.SaveCount);
        Assert.Equal(0, dialogs.ConfirmationCount);
    }

    [Fact]
    public async Task StartNewGame_WhenModeSelectionIsCancelled_DoesNotResetGame()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var dialogs = new FakeUserDialogService { ModeSelectionResult = null };
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator,
            dialogs);

        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        Assert.Equal(0, coordinator.StartNewGameCount);
        Assert.Equal(1, dialogs.ModeSelectionCount);
        Assert.Contains("autosave will be replaced", dialogs.LastModeSelectionMessage);
    }

    [Fact]
    public async Task StartNewGame_WhenTutorialSelected_ResetsGameAndRefreshesSaveSlots()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator);

        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        Assert.Equal(1, coordinator.StartNewGameCount);
        Assert.Equal(NewGameMode.Tutorial, coordinator.StartedMode);
        Assert.Equal("Started a new Tutorial game.", viewModel.SaveStatusMessage);
        Assert.False(viewModel.IsSaveOperationInProgress);
    }

    [Fact]
    public async Task StartNewGame_WhenFreeplaySelected_StartsFreeplayAndRefreshesSaveSlots()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var dialogs = new FakeUserDialogService { ModeSelectionResult = NewGameMode.Freeplay };
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator,
            dialogs);

        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        Assert.Equal(1, coordinator.StartNewGameCount);
        Assert.Equal(NewGameMode.Freeplay, coordinator.StartedMode);
        Assert.Equal("Started a new Freeplay game.", viewModel.SaveStatusMessage);
    }

    [Fact]
    public async Task LoadSelectedSave_WhenConfirmationIsDeclined_DoesNotLoad()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var dialogs = new FakeUserDialogService { ConfirmationResult = false };
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, CreateSession(), coordinator, dialogs);
        var selected = new GameSaveSlotInfo("manual-1", DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5), false);
        viewModel.SelectedSaveSlot = selected;

        await viewModel.LoadSelectedSaveCommand.ExecuteAsync(null);

        Assert.Null(coordinator.LoadedSlot);
    }

    [Fact]
    public async Task DeleteSelectedSave_WhenAutosaveIsSelected_DoesNotDelete()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator();
        var viewModel = CreateViewModel(new FakeThemeService(AppTheme.Dark), store, CreateSession(), coordinator);
        viewModel.SelectedSaveSlot = new GameSaveSlotInfo(
            GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true);

        Assert.False(viewModel.CanDeleteSelectedSave);
        await viewModel.DeleteSelectedSaveCommand.ExecuteAsync(null);

        Assert.Null(coordinator.DeletedSlot);
    }

    [Fact]
    public async Task SaveGame_WhenSavingFails_ShowsTheErrorDialog()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var coordinator = new FakeSaveCoordinator { SaveException = new IOException("Disk is full.") };
        var dialogs = new FakeUserDialogService();
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark),
            store,
            CreateSession(),
            coordinator,
            dialogs);
        viewModel.SaveSlotName = "new-save";

        await viewModel.SaveGameCommand.ExecuteAsync(null);

        Assert.Equal("Save operation failed", dialogs.LastErrorTitle);
        Assert.Equal("Disk is full.", dialogs.LastErrorMessage);
        Assert.False(viewModel.IsSaveOperationInProgress);
    }

    [Fact]
    public void LaunchVsCodeCommand_WhenIntegrationIsStopped_IsDisabled()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var launcher = new FakeVsCodeLauncher();
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark), store, CreateSession(), vsCodeLauncher: launcher);

        Assert.False(viewModel.CanLaunchVsCode);
        Assert.False(viewModel.LaunchVsCodeCommand.CanExecute(null));
        Assert.Equal(0, launcher.LaunchCount);
    }

    [Fact]
    public async Task LaunchVsCodeCommand_WhenIntegrationIsRunning_LaunchesWorkspace()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var dialogs = new FakeUserDialogService();
        var launcher = new FakeVsCodeLauncher();
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark), store, CreateSession(), dialogs: dialogs, vsCodeLauncher: launcher);
        await viewModel.StartIntegrationCommand.ExecuteAsync(null);

        Assert.True(viewModel.CanLaunchVsCode);

        await viewModel.LaunchVsCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, launcher.LaunchCount);
        Assert.Null(dialogs.LastErrorMessage);
    }

    [Fact]
    public async Task LaunchVsCodeAsync_WhenLauncherThrows_ShowsErrorDialog()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));
        var dialogs = new FakeUserDialogService();
        var launcher = new FakeVsCodeLauncher
        {
            Exception = new InvalidOperationException("VS Code was not found on PATH.")
        };
        var viewModel = CreateViewModel(
            new FakeThemeService(AppTheme.Dark), store, CreateSession(), dialogs: dialogs, vsCodeLauncher: launcher);
        await viewModel.StartIntegrationCommand.ExecuteAsync(null);

        await viewModel.LaunchVsCodeCommand.ExecuteAsync(null);

        Assert.Equal("Launch VS Code", dialogs.LastErrorTitle);
        Assert.Equal("VS Code was not found on PATH.", dialogs.LastErrorMessage);
    }

    private static SettingsViewModel CreateViewModel(
        IThemeService themeService,
        ISettingsStore settingsStore,
        IGameSession session,
        FakeSaveCoordinator? coordinator = null,
        FakeUserDialogService? dialogs = null,
        FakeAutosaveStatus? autosave = null,
        FakeVsCodeLauncher? vsCodeLauncher = null) =>
        new(
            themeService,
            settingsStore,
            new FakeNavigationService(),
            session,
            coordinator ?? new FakeSaveCoordinator(),
            autosave ?? new FakeAutosaveStatus(),
            dialogs ?? new FakeUserDialogService(),
            new FakeExternalIntegrationHost(),
            vsCodeLauncher ?? new FakeVsCodeLauncher());

    private static IGameSession CreateSession(GameClock? clock = null) =>
        new GameSession(new FakeGame(clock ?? new GameClock()));

    private sealed class FakeExternalIntegrationHost : IExternalIntegrationHost
    {
        public IntegrationHostStatus Status { get; private set; } = IntegrationHostStatus.Stopped;

        public event EventHandler? StatusChanged;

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            Status = new IntegrationHostStatus(
                IntegrationHostState.Running,
                new Uri("ws://127.0.0.1:1234/"));
            StatusChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            Status = IntegrationHostStatus.Stopped;
            StatusChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public Task RestartAsync(CancellationToken cancellationToken = default)
        {
            Status = new IntegrationHostStatus(
                IntegrationHostState.Running,
                new Uri("ws://127.0.0.1:1234/"));
            StatusChanged?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeVsCodeLauncher : IVsCodeLauncher
    {
        public int LaunchCount { get; private set; }
        public Exception? Exception { get; init; }

        public void Launch()
        {
            LaunchCount++;
            if (Exception is { } exception)
                throw exception;
        }
    }

    private sealed class FakeSaveCoordinator : IGameSaveCoordinator
    {
        public IReadOnlyList<GameSaveSlotInfo> Slots { get; init; } = [];
        public int SaveCount { get; private set; }
        public Exception? SaveException { get; init; }
        public string? LoadedSlot { get; private set; }
        public string? DeletedSlot { get; private set; }

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return SaveException is { } exception
                ? Task.FromException(exception)
                : Task.CompletedTask;
        }

        public int StartNewGameCount { get; private set; }

        public NewGameMode? StartedMode { get; private set; }

        public Task StartNewGameAsync(NewGameMode mode, CancellationToken cancellationToken = default)
        {
            StartNewGameCount++;
            StartedMode = mode;
            return Task.CompletedTask;
        }

        public Task PrestigeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AutosaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default)
        {
            LoadedSlot = slotName;
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Slots);
        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default)
        {
            DeletedSlot = slotName;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAutosaveStatus : IAutosaveControl
    {
        public bool? PeriodicEnabled { get; private set; }
        public bool? ShutdownSaveEnabled { get; private set; }

        public void Configure(bool enablePeriodicAutosave, bool saveOnShutdown)
        {
            PeriodicEnabled = enablePeriodicAutosave;
            ShutdownSaveEnabled = saveOnShutdown;
        }
        public event EventHandler? StatusChanged { add { } remove { } }
        public DateTimeOffset? LastAutosaveAt => null;
        public string? LastError => null;
        public bool IsSaving => false;
    }

    private sealed class FakeUserDialogService : IUserDialogService
    {
        public bool ConfirmationResult { get; init; } = true;
        public NewGameMode? ModeSelectionResult { get; init; } = NewGameMode.Tutorial;
        public int ModeSelectionCount { get; private set; }
        public string? LastModeSelectionMessage { get; private set; }
        public int ConfirmationCount { get; private set; }
        public string? LastConfirmationTitle { get; private set; }
        public string? LastConfirmationMessage { get; private set; }
        public string? LastErrorTitle { get; private set; }
        public string? LastErrorMessage { get; private set; }

        public Task<bool> ConfirmAsync(string title, string message)
        {
            ConfirmationCount++;
            LastConfirmationTitle = title;
            LastConfirmationMessage = message;
            return Task.FromResult(ConfirmationResult);
        }

        public Task<NewGameMode?> SelectNewGameModeAsync(string title, string message)
        {
            ModeSelectionCount++;
            LastModeSelectionMessage = message;
            return Task.FromResult(ModeSelectionResult);
        }

        public Task ShowInformationAsync(string title, string message) => Task.CompletedTask;

        public Task ShowErrorAsync(string title, string message)
        {
            LastErrorTitle = title;
            LastErrorMessage = message;
            return Task.CompletedTask;
        }
    }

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

    private sealed class FakeThemeService(AppTheme currentTheme) : IThemeService
    {
        public AppTheme CurrentTheme { get; private set; } = currentTheme;

        public void Apply(AppTheme theme) => CurrentTheme = theme;
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public object? CurrentViewModel => null;

        public event EventHandler? CurrentViewModelChanged
        {
            add { }
            remove { }
        }

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
        }

        public void NavigateTo(object viewModel)
        {
        }
    }
}
