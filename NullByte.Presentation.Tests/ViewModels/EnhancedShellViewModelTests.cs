using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedShellViewModelTests
{
    [Fact]
    public async Task ShowSystem_WhenNavigationAvailable_OpensFullWindowAndReturnsToPreviousPage()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame
        {
            QueryHandler = query => query is GetDialogueEntriesQuery
                ? new DialogueEntriesQueryResult([])
                : throw new NotSupportedException()
        };
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            shell.ShowCloudServersCommand.Execute(null);
            await shell.ShowSystemCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.System, shell.SelectedPage);
            Assert.False(shell.IsShellContentVisible);
            await shell.CloseSystemCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.CloudServers, shell.SelectedPage);
            Assert.True(shell.IsShellContentVisible);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    private static (EnhancedShellViewModel Shell, IInterfaceSelection Selection, IDisposable[] Disposables)
        Create(FakeGame game, TemporaryDirectory directory, INewGameService? newGames = null)
    {
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        var session = new GameSession(game);
        var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var shell = new EnhancedShellViewModel(
            session,
            terminalViewModel,
            activity,
            selection,
            saves: null,
            new ImmediateDispatcher(),
            newGames: newGames);
        return (shell, selection, [shell, selection, terminalViewModel, activity, session]);
    }

    private static ActivityView FocusedStudy() =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused);

    private static ActivityView BackgroundStudy() =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Background);

    private static void ConfigureBotnetDetails(FakeGame game, Action? onQuery = null)
    {
        game.QueryHandler = query =>
        {
            Assert.IsType<GetBotnetQuery>(query);
            onQuery?.Invoke();
            return new BotnetDetailsQueryResult(
                0.45d,
                12.80m,
                8_000m,
                [new BotnetNodeQueryResult(0, 1, 1, 1, 0.25d, 4_000m, 3_200m, null)]);
        };
    }

    private static void DisposeAll(EnhancedShellViewModel shell, IDisposable[] disposables)
    {
        shell.Dispose();
        foreach (var disposable in disposables)
        {
            if (!ReferenceEquals(disposable, shell))
                disposable.Dispose();
        }
    }

    [Fact]
    public void Constructor_DefaultsToWorkspaceTerminalAndOwnsTopLevelPages()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
            Assert.False(shell.IsBotnetPage);
            Assert.False(shell.IsCloudServersPage);
            Assert.False(shell.IsSettingsPage);
            Assert.True(shell.Workspace.IsTerminalTabActive);
            Assert.False(shell.Workspace.IsJournalTabActive);
            Assert.NotNull(shell.Workspace);
            Assert.NotNull(shell.Botnet);
            Assert.NotNull(shell.Cloud);
            Assert.NotNull(shell.Stats);
            Assert.NotNull(shell.Settings);
            Assert.Equal("00:00", shell.ElapsedTimeDisplay);
            Assert.Equal("1x", shell.SpeedDisplay);
            Assert.Equal(0, shell.NewDialogueEntryCount);
            Assert.False(shell.HasNewDialogueEntries);
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
            Assert.True(shell.ShowBotnetCommand.CanExecute(null));
            Assert.True(shell.ShowCloudServersCommand.CanExecute(null));
            Assert.True(shell.ShowSettingsCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public async Task Navigation_SelectsEachPageAndUpdatesPagePredicates()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        ConfigureBotnetDetails(game);
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            shell.ShowSettingsCommand.Execute(null);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
            Assert.True(shell.IsSettingsPage);
            Assert.False(shell.IsWorkspacePage);
            Assert.False(shell.IsBotnetPage);
            Assert.False(shell.IsCloudServersPage);

            shell.ShowCloudServersCommand.Execute(null);
            Assert.Equal(EnhancedPage.CloudServers, shell.SelectedPage);
            Assert.True(shell.IsCloudServersPage);
            Assert.False(shell.IsSettingsPage);
            Assert.False(shell.IsWorkspacePage);
            Assert.False(shell.IsBotnetPage);

            await shell.ShowBotnetCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Botnet, shell.SelectedPage);
            Assert.True(shell.IsBotnetPage);
            Assert.False(shell.IsCloudServersPage);
            Assert.False(shell.IsSettingsPage);
            Assert.False(shell.IsWorkspacePage);

            shell.ShowWorkspaceCommand.Execute(null);
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
            Assert.False(shell.IsBotnetPage);
            Assert.False(shell.IsCloudServersPage);
            Assert.False(shell.IsSettingsPage);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public async Task NewGameStarted_ReturnsToWorkspaceTerminal()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        var newGames = new FakeNewGameService();
        var (shell, _, disposables) = Create(game, directory, newGames);
        try
        {
            await shell.Workspace.ShowJournalTabCommand.ExecuteAsync(null);
            shell.ShowSettingsCommand.Execute(null);
            Assert.True(shell.IsSettingsPage);
            Assert.True(shell.Workspace.IsJournalTabActive);

            newGames.RaiseGameStarted();

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
            Assert.True(shell.Workspace.IsTerminalTabActive);
            Assert.False(shell.Workspace.IsJournalTabActive);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public async Task ShowBotnet_ActivatesDetailsAndLeavingDeactivatesUntilReentered()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(botnet: new BotnetView(0, 0, 0d, 0m)));
        var queries = 0;
        ConfigureBotnetDetails(game, () => queries++);
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            await shell.ShowBotnetCommand.ExecuteAsync(null);

            Assert.Equal(1, queries);
            Assert.Equal("Buy node ($8,000.00)", shell.Botnet.PurchaseAction);
            var node = Assert.Single(shell.Botnet.Nodes);
            Assert.Equal(0, node.Index);
            Assert.Equal("Node 0 · level 1 · ram 1 · cores 1 · $0.25/s", node.Summary);

            shell.ShowCloudServersCommand.Execute(null);
            Assert.True(shell.IsCloudServersPage);
            game.Publish(FakeGame.CreateView(botnet: new BotnetView(1, 0, 0.25d, 0.25m)));

            Assert.Equal(1, queries);

            await shell.ShowBotnetCommand.ExecuteAsync(null);

            Assert.Equal(2, queries);
            Assert.True(shell.IsBotnetPage);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Theory]
    [InlineData(EnhancedPage.Botnet)]
    [InlineData(EnhancedPage.CloudServers)]
    [InlineData(EnhancedPage.Settings)]
    public async Task Activity_WhenBlockingFromNonWorkspacePage_ReturnsToWorkspaceTerminalAndDisablesNavigation(
        EnhancedPage page)
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        ConfigureBotnetDetails(game);
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            await shell.Workspace.ShowJournalTabCommand.ExecuteAsync(null);
            Assert.True(shell.Workspace.IsJournalTabActive);

            switch (page)
            {
                case EnhancedPage.Botnet:
                    await shell.ShowBotnetCommand.ExecuteAsync(null);
                    break;
                case EnhancedPage.CloudServers:
                    shell.ShowCloudServersCommand.Execute(null);
                    break;
                case EnhancedPage.Settings:
                    shell.ShowSettingsCommand.Execute(null);
                    break;
            }

            Assert.Equal(page, shell.SelectedPage);

            game.Publish(FakeGame.CreateView(activity: FocusedStudy()));

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
            Assert.True(shell.Workspace.IsTerminalTabActive);
            Assert.False(shell.Workspace.IsJournalTabActive);
            Assert.False(shell.Workspace.CanSwitchTabs);
            Assert.False(shell.ShowBotnetCommand.CanExecute(null));
            Assert.False(shell.ShowCloudServersCommand.CanExecute(null));
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public async Task Activity_WhenBlockingOnBotnet_DeactivatesDetailsUntilUnblockedAndReentered()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(botnet: new BotnetView(0, 0, 0d, 0m)));
        var queries = 0;
        ConfigureBotnetDetails(game, () => queries++);
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            await shell.ShowBotnetCommand.ExecuteAsync(null);
            Assert.Equal(1, queries);

            game.Publish(FakeGame.CreateView(
                activity: FocusedStudy(),
                botnet: new BotnetView(1, 0, 0.25d, 0.25m)));

            Assert.True(shell.IsWorkspacePage);
            Assert.True(shell.Workspace.IsTerminalTabActive);
            Assert.Equal(1, queries);

            game.Publish(FakeGame.CreateView(
                activity: BackgroundStudy(),
                botnet: new BotnetView(2, 0, 0.5d, 0.75m)));

            Assert.Equal(1, queries);
            Assert.True(shell.ShowBotnetCommand.CanExecute(null));
            Assert.True(shell.IsWorkspacePage);

            await shell.ShowBotnetCommand.ExecuteAsync(null);

            Assert.Equal(2, queries);
            Assert.True(shell.IsBotnetPage);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public async Task Navigation_WhileBlocked_DisabledCommandsCannotChangePage()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        var queries = 0;
        ConfigureBotnetDetails(game, () => queries++);
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            game.Publish(FakeGame.CreateView(activity: FocusedStudy()));
            Assert.True(shell.IsWorkspacePage);

            shell.ShowSettingsCommand.Execute(null);
            shell.ShowCloudServersCommand.Execute(null);
            await shell.ShowBotnetCommand.ExecuteAsync(null);

            Assert.True(shell.IsWorkspacePage);
            Assert.Equal(0, queries);

            shell.ShowWorkspaceCommand.Execute(null);
            Assert.True(shell.IsWorkspacePage);

            game.Publish(FakeGame.CreateView(activity: BackgroundStudy()));

            Assert.True(shell.ShowSettingsCommand.CanExecute(null));
            Assert.True(shell.ShowCloudServersCommand.CanExecute(null));
            Assert.True(shell.ShowBotnetCommand.CanExecute(null));
            Assert.True(shell.IsWorkspacePage);

            shell.ShowSettingsCommand.Execute(null);

            Assert.True(shell.IsSettingsPage);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public void Activity_WhenAlreadyBlockingAtConstruction_StartsWorkspaceWithNavigationDisabled()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: FocusedStudy()));
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            Assert.True(shell.IsWorkspacePage);
            Assert.True(shell.Workspace.IsTerminalTabActive);
            Assert.False(shell.ShowBotnetCommand.CanExecute(null));
            Assert.False(shell.ShowCloudServersCommand.CanExecute(null));
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));

            shell.ShowSettingsCommand.Execute(null);
            shell.ShowCloudServersCommand.Execute(null);

            Assert.True(shell.IsWorkspacePage);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public void Clock_TracksElapsedTimeWhileNavigatingPages()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame
        {
            Clock = new GameClock(TimeSpan.FromSeconds(65), 1d, false)
        };
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            Assert.Equal("01:05", shell.ElapsedTimeDisplay);

            shell.ShowCloudServersCommand.Execute(null);
            game.Publish(
                FakeGame.CreateView(),
                new GameClock(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(2), 1d, false));

            Assert.True(shell.IsCloudServersPage);
            Assert.Equal("01:00:02", shell.ElapsedTimeDisplay);

            shell.ShowSettingsCommand.Execute(null);
            game.Publish(
                FakeGame.CreateView(),
                new GameClock(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(3), 1d, false));

            Assert.True(shell.IsSettingsPage);
            Assert.Equal("02:03:00", shell.ElapsedTimeDisplay);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public void Clock_TracksSpeedMultiplierAndPausedState()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame
        {
            Clock = new GameClock(TimeSpan.FromSeconds(65), 2.5d, false)
        };
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            Assert.Equal("2.5x", shell.SpeedDisplay);

            game.Publish(
                FakeGame.CreateView(),
                new GameClock(TimeSpan.FromSeconds(66), 10d, false));

            Assert.Equal("10x", shell.SpeedDisplay);

            game.Publish(
                FakeGame.CreateView(),
                new GameClock(TimeSpan.FromSeconds(67), 1d, true));

            Assert.Equal("Paused", shell.SpeedDisplay);

            game.Publish(
                FakeGame.CreateView(),
                new GameClock(TimeSpan.FromSeconds(68), 1d, false));

            Assert.Equal("1x", shell.SpeedDisplay);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public void DialogueBadge_TracksAvailableIncompleteEntriesAndHidesAtZero()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(newDialogueEntryCount: 3));
        var (shell, _, disposables) = Create(game, directory);
        try
        {
            Assert.Equal(3, shell.NewDialogueEntryCount);
            Assert.True(shell.HasNewDialogueEntries);

            game.Publish(FakeGame.CreateView(newDialogueEntryCount: 1));

            Assert.Equal(1, shell.NewDialogueEntryCount);
            Assert.True(shell.HasNewDialogueEntries);

            game.Publish(FakeGame.CreateView(newDialogueEntryCount: 0));

            Assert.Equal(0, shell.NewDialogueEntryCount);
            Assert.False(shell.HasNewDialogueEntries);
        }
        finally
        {
            DisposeAll(shell, disposables);
        }
    }

    [Fact]
    public void Dispose_DisposesAllChildViewModelsAndStopsUpdates()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame
        {
            Clock = new GameClock(TimeSpan.FromMinutes(1), 1d, false)
        };
        game.Publish(FakeGame.CreateView(
            player: new PlayerView(10m, "home", "home", string.Empty, 1, 0d),
            narrative:
            [
                new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false)
            ],
            botnet: new BotnetView(1, 0, 0.2d, 0.2m)));
        var (shell, _, disposables) = Create(game, directory);
        var elapsed = shell.ElapsedTimeDisplay;
        var botnetSummary = shell.Botnet.Summary;
        var cloudMoney = shell.Cloud.MoneyDisplay;
        var statsMoney = shell.Stats.MoneyDisplay;
        var journalCount = shell.Workspace.Journal.EntryCount;

        shell.Dispose();
        foreach (var disposable in disposables)
        {
            if (!ReferenceEquals(disposable, shell))
                disposable.Dispose();
        }

        game.Publish(
            FakeGame.CreateView(
                player: new PlayerView(99m, "home", "home", string.Empty, 1, 0d),
                narrative:
                [
                    new NarrativeEntryView(2, "entries.second", "Second entry.", Lifetime.Permanent, false)
                ],
                botnet: new BotnetView(2, 1, 0.5d, 2m)),
            new GameClock(TimeSpan.FromMinutes(5), 1d, false));

        Assert.Equal(elapsed, shell.ElapsedTimeDisplay);
        Assert.Equal(botnetSummary, shell.Botnet.Summary);
        Assert.Equal(cloudMoney, shell.Cloud.MoneyDisplay);
        Assert.Equal(statsMoney, shell.Stats.MoneyDisplay);
        Assert.Equal(journalCount, shell.Workspace.Journal.EntryCount);
    }

    private sealed class FakeNewGameService : INewGameService
    {
        public event Action? GameStarted;

        public Task<NewGameResult> StartNewGameAsync(
            GameMode mode,
            CancellationToken cancellationToken = default)
        {
            GameStarted?.Invoke();
            return Task.FromResult(NewGameResult.Success());
        }

        public void RaiseGameStarted() => GameStarted?.Invoke();
    }
}
