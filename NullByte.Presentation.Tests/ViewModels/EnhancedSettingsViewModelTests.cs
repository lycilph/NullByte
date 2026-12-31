using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedSettingsViewModelTests
{
    [Fact]
    public async Task Selector_DisabledWithKestrelHintWhileLockedAndSwitchesWhenUnlocked()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var game = new FakeGame();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        using var viewModel = new EnhancedSettingsViewModel(selection);

        Assert.True(viewModel.IsClassicSelected);
        Assert.False(viewModel.IsEnhancedSelected);
        Assert.False(viewModel.IsEnhancedUnlocked);
        Assert.Contains("Kestrel-IX", viewModel.EnhancedLockHint, StringComparison.Ordinal);
        Assert.False(viewModel.CanSelectEnhanced);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));

        Assert.True(viewModel.IsEnhancedUnlocked);
        Assert.Equal(string.Empty, viewModel.EnhancedLockHint);
        Assert.True(viewModel.CanSelectEnhanced);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));

        await viewModel.SelectEnhancedCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsEnhancedSelected);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.True(viewModel.SelectClassicCommand.CanExecute(null));

        await viewModel.SelectClassicCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsClassicSelected);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
    }

    [Fact]
    public async Task Selector_WhenSelectionRejected_ShowsStatusAndRecovers()
    {
        var selection = new StubInterfaceSelection
        {
            IsEnhancedUnlocked = true
        };
        selection.SelectHandler = _ => Task.FromResult(
            InterfaceSelectionResult.Rejected("Unable to save interface preference."));
        using var viewModel = new EnhancedSettingsViewModel(selection);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));

        await viewModel.SelectEnhancedCommand.ExecuteAsync(null);

        Assert.Equal("Unable to save interface preference.", viewModel.Status);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.Single(selection.Requests);
        Assert.Equal(InterfaceKind.Enhanced, selection.Requests[0]);
    }

    [Fact]
    public async Task Selector_WhileSelectionInFlight_DisablesBothOptions()
    {
        var selection = new StubInterfaceSelection
        {
            IsEnhancedUnlocked = true
        };
        var pending = new TaskCompletionSource<InterfaceSelectionResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        selection.SelectHandler = _ => pending.Task;
        using var viewModel = new EnhancedSettingsViewModel(selection);

        var changedProperties = new List<string>();
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
                changedProperties.Add(args.PropertyName);
        };

        var command = viewModel.SelectEnhancedCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.SelectClassicCommand.CanExecute(null));
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.Contains(nameof(EnhancedSettingsViewModel.IsClassicOptionEnabled), changedProperties);
        Assert.Contains(nameof(EnhancedSettingsViewModel.IsEnhancedOptionEnabled), changedProperties);

        selection.EffectiveInterface = InterfaceKind.Enhanced;
        pending.SetResult(InterfaceSelectionResult.Success());
        await command;

        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.IsEnhancedSelected);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.True(viewModel.SelectClassicCommand.CanExecute(null));
    }

    [Fact]
    public async Task ThemeSelector_PersistsLightAndDarkWithoutChangingOtherSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            Theme = ThemeKinds.Light,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        using var viewModel = new EnhancedSettingsViewModel(new StubInterfaceSelection(), settings);

        Assert.False(viewModel.IsDarkThemeSelected);
        Assert.True(viewModel.IsLightThemeSelected);
        Assert.True(viewModel.CanEditTheme);
        Assert.False(viewModel.SelectLightThemeCommand.CanExecute(null));
        Assert.True(viewModel.SelectDarkThemeCommand.CanExecute(null));

        await viewModel.SelectDarkThemeCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsDarkThemeSelected);
        Assert.False(viewModel.IsLightThemeSelected);
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.False(viewModel.SelectDarkThemeCommand.CanExecute(null));
        Assert.True(viewModel.SelectLightThemeCommand.CanExecute(null));
        var afterDark = settings.Load();
        Assert.Equal(InterfaceKinds.Enhanced, afterDark.Interface);
        Assert.Equal(ThemeKinds.Dark, afterDark.Theme);
        Assert.False(afterDark.AutosaveEnabled);
        Assert.False(afterDark.SaveOnCloseAndLoadOnStart);

        await viewModel.SelectLightThemeCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLightThemeSelected);
        Assert.Equal(AppTheme.Light, settings.Theme);
        var afterLight = settings.Load();
        Assert.Equal(InterfaceKinds.Enhanced, afterLight.Interface);
        Assert.Equal(ThemeKinds.Light, afterLight.Theme);
        Assert.False(afterLight.AutosaveEnabled);
        Assert.False(afterLight.SaveOnCloseAndLoadOnStart);
    }

    [Fact]
    public async Task ThemeSelector_WhenRejected_ShowsStatusAndKeepsSelection()
    {
        var settings = new StubSettingsService
        {
            ThrowOnThemeUpdate = true
        };
        using var viewModel = new EnhancedSettingsViewModel(new StubInterfaceSelection(), settings);

        await viewModel.SelectLightThemeCommand.ExecuteAsync(null);

        Assert.Contains("Unable to save theme", viewModel.Status, StringComparison.Ordinal);
        Assert.True(viewModel.IsDarkThemeSelected);
        Assert.False(viewModel.IsLightThemeSelected);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.SelectLightThemeCommand.CanExecute(null));
        Assert.Equal([AppTheme.Light], settings.ThemeRequests);
    }

    [Fact]
    public async Task AutosaveToggles_PersistCombinedPreferenceWithoutChangingInterfacePreference()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var selection = new StubInterfaceSelection();
        using var viewModel = new EnhancedSettingsViewModel(selection, settings);

        Assert.True(viewModel.AutosaveEnabled);
        Assert.True(viewModel.SaveOnCloseAndLoadOnStart);
        Assert.True(viewModel.CanEditAutosave);
        Assert.True(viewModel.ToggleAutosaveCommand.CanExecute(null));
        Assert.True(viewModel.ToggleSaveOnCloseAndLoadOnStartCommand.CanExecute(null));

        await viewModel.ToggleAutosaveCommand.ExecuteAsync(null);

        Assert.False(viewModel.AutosaveEnabled);
        Assert.True(viewModel.SaveOnCloseAndLoadOnStart);
        var afterAutosave = settings.Load();
        Assert.Equal(InterfaceKinds.Enhanced, afterAutosave.Interface);
        Assert.False(afterAutosave.AutosaveEnabled);
        Assert.True(afterAutosave.SaveOnCloseAndLoadOnStart);

        await viewModel.ToggleSaveOnCloseAndLoadOnStartCommand.ExecuteAsync(null);

        Assert.False(viewModel.AutosaveEnabled);
        Assert.False(viewModel.SaveOnCloseAndLoadOnStart);
        var afterCombined = settings.Load();
        Assert.Equal(InterfaceKinds.Enhanced, afterCombined.Interface);
        Assert.False(afterCombined.AutosaveEnabled);
        Assert.False(afterCombined.SaveOnCloseAndLoadOnStart);
    }

    [Fact]
    public async Task AutosaveToggle_WhenRejected_ShowsStatusAndKeepsValue()
    {
        var settings = new StubSettingsService
        {
            ThrowOnAutosaveUpdate = true
        };
        using var viewModel = new EnhancedSettingsViewModel(new StubInterfaceSelection(), settings);

        await viewModel.ToggleAutosaveCommand.ExecuteAsync(null);

        Assert.Contains("Unable to save autosave settings", viewModel.Status, StringComparison.Ordinal);
        Assert.True(viewModel.AutosaveEnabled);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.ToggleAutosaveCommand.CanExecute(null));
        Assert.Equal([false], settings.AutosaveRequests);
    }

    [Fact]
    public async Task StartupToggle_PersistsSkipStartupAnimationWithoutChangingOtherSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        using var viewModel = new EnhancedSettingsViewModel(new StubInterfaceSelection(), settings);

        Assert.False(viewModel.SkipStartupAnimation);
        Assert.True(viewModel.CanEditStartup);
        Assert.True(viewModel.ToggleSkipStartupAnimationCommand.CanExecute(null));

        await viewModel.ToggleSkipStartupAnimationCommand.ExecuteAsync(null);

        Assert.True(viewModel.SkipStartupAnimation);
        Assert.False(viewModel.AutosaveEnabled);
        Assert.False(viewModel.SaveOnCloseAndLoadOnStart);
        var saved = settings.Load();
        Assert.True(saved.SkipStartupAnimation);
        Assert.False(saved.AutosaveEnabled);
        Assert.False(saved.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, saved.Interface);

        await viewModel.ToggleSkipStartupAnimationCommand.ExecuteAsync(null);

        Assert.False(viewModel.SkipStartupAnimation);
        Assert.False(settings.Load().SkipStartupAnimation);
    }

    [Fact]
    public async Task StartupToggle_WhenRejected_ShowsStatusAndKeepsValue()
    {
        var settings = new StubSettingsService
        {
            ThrowOnStartupUpdate = true
        };
        using var viewModel = new EnhancedSettingsViewModel(new StubInterfaceSelection(), settings);

        await viewModel.ToggleSkipStartupAnimationCommand.ExecuteAsync(null);

        Assert.Contains("Unable to save startup settings", viewModel.Status, StringComparison.Ordinal);
        Assert.False(viewModel.SkipStartupAnimation);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.ToggleSkipStartupAnimationCommand.CanExecute(null));
        Assert.Equal([true], settings.SkipStartupRequests);
    }

    [Fact]
    public async Task NewGameCard_StartsGameThroughOldStyleDialog()
    {
        var selection = new StubInterfaceSelection();
        var newGames = new StubNewGameService();
        var dialogs = new FakeDialogService();
        var game = new FakeGame();
        using var viewModel = new EnhancedSettingsViewModel(
            selection,
            newGames: newGames,
            game: game,
            dispatcher: new ImmediateDispatcher(),
            dialogs: dialogs);

        Assert.Equal("Tutorial", viewModel.CurrentModeDisplay);
        Assert.True(viewModel.CanStartNewGame);
        Assert.True(viewModel.StartNewGameCommand.CanExecute(null));

        dialogs.NewGameModes.Enqueue(null);
        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        var dialog = Assert.IsType<NewGameDialogViewModel>(dialogs.LastDialog);
        Assert.Equal("Start new game", dialog.Title);
        Assert.Equal(
            "Your current game progress and autosave will be replaced. Manual save slots will be kept.",
            dialog.Message);
        Assert.Empty(newGames.Requests);
        Assert.Empty(viewModel.NewGameStatus);

        dialogs.NewGameModes.Enqueue(GameMode.Freeplay);
        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        Assert.Equal([GameMode.Freeplay], newGames.Requests);
        Assert.Equal("Started a new Freeplay game.", viewModel.NewGameStatus);
        Assert.Empty(viewModel.Status);
        Assert.Equal(2, dialogs.Calls);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.CanStartNewGame);
        Assert.True(viewModel.StartNewGameCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView() with { Mode = GameMode.Freeplay });
        Assert.Equal("Freeplay", viewModel.CurrentModeDisplay);
    }

    [Fact]
    public async Task NewGameCard_WhenServiceFails_ShowsErrorOnPageAndClearsBusy()
    {
        var newGames = new StubNewGameService
        {
            Result = NewGameResult.Failure("Runtime creation failed.")
        };
        var dialogs = new FakeDialogService();
        dialogs.NewGameModes.Enqueue(GameMode.Freeplay);
        using var viewModel = new EnhancedSettingsViewModel(
            new StubInterfaceSelection(),
            newGames: newGames,
            game: new FakeGame(),
            dispatcher: new ImmediateDispatcher(),
            dialogs: dialogs);

        await viewModel.StartNewGameCommand.ExecuteAsync(null);

        Assert.Equal([GameMode.Freeplay], newGames.Requests);
        Assert.False(viewModel.IsBusy);
        Assert.Contains("Unable to start a new Freeplay game", viewModel.Status, StringComparison.Ordinal);
        Assert.Contains("Runtime creation failed.", viewModel.Status, StringComparison.Ordinal);
        Assert.Empty(viewModel.NewGameStatus);
        Assert.True(viewModel.StartNewGameCommand.CanExecute(null));
    }

    [Fact]
    public void NewGameCard_WithoutServiceOrDialogs_DisablesButton()
    {
        using var withoutService = new EnhancedSettingsViewModel(new StubInterfaceSelection());
        Assert.False(withoutService.CanStartNewGame);
        Assert.False(withoutService.StartNewGameCommand.CanExecute(null));

        using var withoutDialogs = new EnhancedSettingsViewModel(
            new StubInterfaceSelection(),
            newGames: new StubNewGameService());
        Assert.False(withoutDialogs.CanStartNewGame);
        Assert.False(withoutDialogs.StartNewGameCommand.CanExecute(null));
    }

    private sealed class StubNewGameService : INewGameService
    {
        public event Action? GameStarted;

        public List<GameMode> Requests { get; } = [];

        public NewGameResult Result { get; init; } = NewGameResult.Success();

        public Task<NewGameResult> StartNewGameAsync(
            GameMode mode,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(mode);
            if (Result.IsSuccess)
                GameStarted?.Invoke();
            return Task.FromResult(Result);
        }
    }

    private sealed class StubInterfaceSelection : IInterfaceSelection
    {
        public InterfaceKind EffectiveInterface { get; set; } = InterfaceKind.Classic;

        public InterfaceKind StoredPreference => EffectiveInterface;

        public bool IsEnhancedUnlocked { get; set; }

        public event Action? Changed;

        public List<InterfaceKind> Requests { get; } = [];

        public Func<InterfaceKind, Task<InterfaceSelectionResult>> SelectHandler { get; set; } =
            _ => Task.FromResult(InterfaceSelectionResult.Success());

        public IReadOnlyList<InterfaceOption> GetOptions() =>
        [
            new InterfaceOption(InterfaceKind.Classic, "Classic", true, EffectiveInterface == InterfaceKind.Classic),
            new InterfaceOption(InterfaceKind.Enhanced, "Enhanced", IsEnhancedUnlocked, EffectiveInterface == InterfaceKind.Enhanced)
        ];

        public Task<InterfaceSelectionResult> SelectAsync(
            InterfaceKind kind,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(kind);
            return SelectHandler(kind);
        }

        public void RaiseChanged() => Changed?.Invoke();
    }

    private sealed class StubSettingsService : ISettingsService
    {
        public AppTheme Theme { get; set; } = AppTheme.Dark;

        public bool AutosaveEnabled { get; set; } = true;

        public bool SaveOnCloseAndLoadOnStart { get; set; } = true;

        public bool SkipStartupAnimation { get; set; }

        public bool ThrowOnThemeUpdate { get; init; }

        public bool ThrowOnAutosaveUpdate { get; init; }

        public bool ThrowOnStartupUpdate { get; init; }

        public List<AppTheme> ThemeRequests { get; } = [];

        public List<bool> AutosaveRequests { get; } = [];

        public List<bool> SkipStartupRequests { get; } = [];

        public event Action? Changed
        {
            add { }
            remove { }
        }

        public PresentationSettings Load() => new()
        {
            Theme = ThemeKinds.ToPreference(Theme),
            AutosaveEnabled = AutosaveEnabled,
            SaveOnCloseAndLoadOnStart = SaveOnCloseAndLoadOnStart,
            SkipStartupAnimation = SkipStartupAnimation
        };

        public void Save(PresentationSettings settings)
        {
            Theme = ThemeKinds.ParseOrDefault(settings.Theme);
            AutosaveEnabled = settings.AutosaveEnabled;
            SaveOnCloseAndLoadOnStart = settings.SaveOnCloseAndLoadOnStart;
            SkipStartupAnimation = settings.SkipStartupAnimation;
        }

        public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
        {
            var updated = update(Load());
            Save(updated);
            return updated;
        }

        public Task SetThemeAsync(AppTheme theme)
        {
            ThemeRequests.Add(theme);
            if (ThrowOnThemeUpdate)
                return Task.FromException(new IOException("Settings are read-only."));

            Theme = theme;
            return Task.CompletedTask;
        }

        public Task SetAutosaveEnabledAsync(bool enabled)
        {
            AutosaveRequests.Add(enabled);
            if (ThrowOnAutosaveUpdate)
                return Task.FromException(new IOException("Settings are read-only."));

            AutosaveEnabled = enabled;
            return Task.CompletedTask;
        }

        public Task SetSaveOnCloseAndLoadOnStartAsync(bool enabled)
        {
            SaveOnCloseAndLoadOnStart = enabled;
            return Task.CompletedTask;
        }

        public Task SetSkipStartupAnimationAsync(bool enabled)
        {
            SkipStartupRequests.Add(enabled);
            if (ThrowOnStartupUpdate)
                return Task.FromException(new IOException("Settings are read-only."));

            SkipStartupAnimation = enabled;
            return Task.CompletedTask;
        }
    }
}
