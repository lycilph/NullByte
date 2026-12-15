using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.ViewModels.Workspace;
using System.Collections.Immutable;
using System.Reactive.Subjects;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class JournalViewModelTests
{
    [Fact]
    public async Task Refresh_TutorialEntries_SetsHeroToNewestGuideAndMarksItNew()
    {
        var game = new FakeGame(CreateView("Tutorial", ["player.inspect", "host.controls"]));
        game.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime and player state with: status\nAvailable commands: status, money, skills", null, 0),
            new("journal.host", "HOST CONTROLS", "Use help to see available commands. save and load manage your saves. exit leaves the game.\nAvailable commands: help, journal, save, load, saves, reset, clear, exit (quit)", "Status inspected", 1)
        ];
        await using var session = new GameSession(game);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Equal(2, viewModel.Entries.Count);
        Assert.True(viewModel.IsJournalAvailable);
        Assert.Equal("journal.host", viewModel.HeroEntry?.Id);
        Assert.True(viewModel.HasHeroEntry);
        Assert.True(viewModel.HasNewGuide);
        Assert.Equal("2 guides unlocked", viewModel.GuideCountText);

        var hero = viewModel.HeroEntry!;
        Assert.True(hero.IsNewest);
        Assert.Equal("NEW", hero.StatusText);
        Assert.Equal("●", hero.MarkerText);
        Assert.Equal("Unlocked by: Status inspected", hero.UnlockedByText);
        Assert.True(hero.IsExpanded);
        Assert.Equal("Use help to see available commands. save and load manage your saves. exit leaves the game.", hero.Body);
        Assert.Equal(["help", "journal", "save", "load", "saves", "reset", "clear", "exit (quit)"], hero.Commands);

        var status = viewModel.Entries[0];
        Assert.False(status.IsNewest);
        Assert.Equal("UNLOCKED", status.StatusText);
        Assert.Equal("Available from session start", status.UnlockedByText);
        Assert.False(status.IsExpanded);
    }

    [Fact]
    public async Task SetOpened_True_ClearsNewGuideFlag()
    {
        var game = new FakeGame(CreateView("Tutorial", ["player.inspect"]));
        game.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0)
        ];
        await using var session = new GameSession(game);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        Assert.True(viewModel.HasNewGuide);

        viewModel.SetOpened(true);

        Assert.False(viewModel.HasNewGuide);
    }

    [Fact]
    public async Task Refresh_NewCapabilityUnlocksNewerGuide_RaisesNewGuideFlagAfterBeingSeen()
    {
        var game = new FakeGame(CreateView("Tutorial", ["player.inspect"]));
        game.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0)
        ];
        await using var session = new GameSession(game);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        viewModel.SetOpened(true);
        viewModel.SetOpened(false);
        Assert.False(viewModel.HasNewGuide);

        game.GuideEntries =
        [
            .. game.GuideEntries,
            new("journal.host", "HOST CONTROLS", "Use help to see available commands.\nAvailable commands: help, journal", "Status inspected", 1)
        ];
        game.Publish(CreateView("Tutorial", ["player.inspect", "host.controls"]));
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Equal("journal.host", viewModel.HeroEntry?.Id);
        Assert.True(viewModel.HasNewGuide);
    }

    [Fact]
    public async Task Refresh_Freeplay_HasNoHeroAndNoNewGuide()
    {
        var game = new FakeGame(CreateView("Freeplay", ["player.inspect", "network.scan"]));
        game.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0),
            new("journal.scan", "NETWORK DISCOVERY", "Use scan to discover hosts.\nAvailable command: scan", "Status inspected", 1)
        ];
        await using var session = new GameSession(game);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Null(viewModel.HeroEntry);
        Assert.False(viewModel.HasHeroEntry);
        Assert.True(viewModel.ShowFreeplayHero);
        Assert.False(viewModel.HasNewGuide);
        Assert.Equal("Granted in Freeplay", viewModel.Entries[1].UnlockedByText);
        Assert.Equal("2 guides available", viewModel.GuideCountText);
    }

    [Fact]
    public async Task Refresh_HostControlsUnlockedByFirstStatus_JournalBecomesAvailable()
    {
        var game = new FakeGame(CreateView("Tutorial", ["player.inspect"]));
        game.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0)
        ];
        await using var session = new GameSession(game);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        Assert.False(viewModel.IsJournalAvailable);

        game.GuideEntries =
        [
            .. game.GuideEntries,
            new("journal.host", "HOST CONTROLS", "Use help to see available commands.\nAvailable commands: help, journal", "Status inspected", 1),
            new("journal.scan", "NETWORK DISCOVERY", "Use scan to discover hosts.\nAvailable command: scan", "Status inspected", 2)
        ];
        game.Publish(CreateView("Tutorial", ["player.inspect", "host.controls", "network.scan"]));
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.True(viewModel.IsJournalAvailable);
        Assert.Equal("journal.scan", viewModel.HeroEntry?.Id);
    }

    [Fact]
    public void ParseContent_AuthoredGuideText_SplitsBodyAndCommands()
    {
        var (body, commands) = JournalGuideEntryViewModel.ParseContent(
            "Use nuke <host> when your hacking level is sufficient.\nAvailable commands: nuke <host>, openport <port>");

        Assert.Equal("Use nuke <host> when your hacking level is sufficient.", body);
        Assert.Equal(["nuke <host>", "openport <port>"], commands);
    }

    [Fact]
    public async Task SessionChanged_NewGameReplacesCurrentGame_ResetsToNewRunGuides()
    {
        var firstGame = new FakeGame(CreateView("Freeplay", ["player.inspect", "factions.inspect"]));
        firstGame.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0),
            new("journal.factions", "FACTIONS", "Factions invite you once you meet their conditions.\nAvailable commands: factions, faction", "First backdoor", 14)
        ];
        await using var session = new GameSession(firstGame);
        using var viewModel = new JournalViewModel(session);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        Assert.Equal(2, viewModel.Entries.Count);
        Assert.True(viewModel.IsFreeplay);

        var secondGame = new FakeGame(CreateView("Tutorial", ["player.inspect"]));
        secondGame.GuideEntries =
        [
            new("journal.status", "STATUS", "Inspect the local runtime.\nAvailable command: status", null, 0)
        ];
        await session.ReplaceAsync(secondGame);
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.False(viewModel.IsFreeplay);
        Assert.False(viewModel.IsJournalAvailable);
        Assert.Single(viewModel.Entries);
        Assert.Equal("journal.status", viewModel.HeroEntry?.Id);
        Assert.Equal("1 guide unlocked", viewModel.GuideCountText);
        Assert.True(viewModel.HasNewGuide);
    }

    private static GameDynamicView CreateView(string mode, string[] capabilityIds) => new(
        0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, [])
    {
        ProgressionMode = mode,
        AvailableCapabilityIds = [.. capabilityIds]
    };

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeGame(GameDynamicView current) : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();

        public ImmutableArray<JournalGuideEntry> GuideEntries { get; set; } = [];

        public GameDynamicView Current { get; private set; } = current;

        public IObservable<GameDynamicView> Views => views;

        public IObservable<GameEvent> Events => System.Reactive.Linq.Observable.Empty<GameEvent>();

        public GameClock Clock { get; } = new();

        public void Publish(GameDynamicView view)
        {
            Current = view;
            views.OnNext(view);
        }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
            Task.FromResult(CommandResult<TResult>.Success(default!));

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            if (query is GetJournalGuideQuery)
                return Task.FromResult((TResult)(object)GuideEntries);

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
