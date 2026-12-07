using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandDispatcherTests
{
    [Fact]
    public async Task Dispatch_HelpCommand_ListsSupportedGameCommands()
    {
        await using var game = CreateGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        var result = dispatcher.Dispatch("help");

        Assert.False(result.ClearOutput);
        Assert.Contains(result.Output, entry => entry.Text == "Available commands:");
        Assert.Contains(result.Output, entry => entry.Text.Contains("hack <hostname>"));
        Assert.Contains(result.Output, entry => entry.Text.Contains("network"));
        Assert.Contains(result.Output, entry => entry.Text.Contains("cancel"));
    }

    [Fact]
    public async Task Dispatch_MultiWordTestCommand_RecognizesCompleteCommandPath()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("test multi word");

        Assert.Contains(result.Output, entry =>
            entry.Text == "Multi-word command recognized: test multi word.");
        Assert.Equal(TerminalOutputKind.Narrative, result.Output[0].Kind);
    }

    [Fact]
    public async Task Dispatch_MultiWordTestCommand_RejectsIncompleteCommandPath()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("test multi");

        Assert.Contains(result.Output, entry =>
            entry.Text == "Usage: test multi word");
    }

    [Fact]
    public async Task Dispatch_StatusCommand_ReportsCurrentGameSnapshotAndClock()
    {
        await using var game = CreateGame(playerMoney: 125);

        var result = new TerminalCommandDispatcher(game).Dispatch("status");

        Assert.Contains(result.Output, entry => entry.Text == "Player funds: $125");
        Assert.Contains(result.Output, entry => entry.Text == "Discovered servers: 1");
        Assert.Contains(result.Output, entry => entry.Text == "Game speed: 1x");
        Assert.Contains(result.Output, entry => entry.Text == "Active operations: 0");
    }

    [Fact]
    public async Task Dispatch_AfterSessionReplacement_UsesNewGame()
    {
        var original = CreateGame(playerMoney: 10);
        var replacement = CreateGame(playerMoney: 250);
        await using var session = new GameSession(original);
        using var dispatcher = new TerminalCommandDispatcher(session);

        await session.ReplaceAsync(replacement);

        var result = dispatcher.Dispatch("status");

        Assert.Contains(result.Output, entry => entry.Text == "Player funds: $250");
    }

    [Fact]
    public async Task Dispatch_NetworkCommand_ListsDiscoveredServers()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("network");

        Assert.Equal("Discovered network:", result.Output[0].Text);
        Assert.Contains(result.Output, entry => entry.Text.Contains("home"));
    }

    [Fact]
    public async Task Dispatch_HackCommandWithoutHostname_ReturnsUsage()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("hack");

        Assert.Contains(result.Output, entry => entry.Text == "Usage: hack <hostname>");
    }

    [Fact]
    public async Task Dispatch_HackCommand_QuotedHostname_PreservesEmbeddedWhitespace()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        var result = dispatcher.Dispatch("hack \"backup server\"");

        Assert.Contains(result.Output, entry =>
            entry.Text == "Initiating hack against backup server...");
        var command = Assert.IsType<HackCommand>(game.LastCommand);
        Assert.Equal("backup server", command.Hostname);
    }

    [Fact]
    public async Task Dispatch_MalformedQuotedInput_ReturnsParseErrorWithoutSubmittingCommand()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        var result = dispatcher.Dispatch("hack \"backup server");

        Assert.Contains(result.Output, entry =>
            entry.Text.Contains("double quoted argument is not closed", StringComparison.Ordinal));
        Assert.Null(game.LastCommand);
    }

    [Fact]
    public async Task Dispatch_WhitespaceOnlyInput_ReturnsNoOutput()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("  \t ");

        Assert.False(result.ClearOutput);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task Dispatch_HackCommand_ReportsAsynchronousCompletion()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);
        var completion = new TaskCompletionSource<TerminalOutputEntry>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.OutputProduced += entry =>
        {
            if (entry.Text.StartsWith("Hack against foodnstuff succeeded.", StringComparison.Ordinal))
                completion.TrySetResult(entry);
        };

        var result = dispatcher.Dispatch("hack foodnstuff");

        Assert.Contains(result.Output, entry => entry.Text == "Initiating hack against foodnstuff...");
        Assert.Equal(ActorKind.Terminal, game.LastActor?.Kind);
        game.CompleteHack(new HackResult(true, 250m, 1.2));

        var output = await completion.Task.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        Assert.Equal(
            "Hack against foodnstuff succeeded. $250 transferred.",
            output.Text);
        Assert.Equal(TerminalOutputKind.Narrative, output.Kind);
    }

    [Fact]
    public async Task GameViewChanged_TerminalOwnedOperation_ProjectsProgress()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        dispatcher.Dispatch("hack foodnstuff");
        game.PublishView(new GameView(
            0,
            ImmutableArray<GameServerView>.Empty,
            ImmutableArray.Create(new GameOperationView(
                "operation-1",
                "hack",
                "foodnstuff",
                new Actor(ActorKind.Terminal, ""),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(4)))));

        Assert.Equal("hack", dispatcher.ActiveOperation?.Type);
        Assert.Equal("foodnstuff", dispatcher.ActiveOperation?.Target);
        Assert.Equal(0.25, dispatcher.ActiveOperation?.Progress);
    }

    [Fact]
    public async Task GameViewChanged_ScriptOwnedOperation_DoesNotBlockTerminal()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        dispatcher.Dispatch("hack foodnstuff");
        game.PublishView(new GameView(
            0,
            ImmutableArray<GameServerView>.Empty,
            ImmutableArray.Create(new GameOperationView(
                "operation-1",
                "hack",
                "foodnstuff",
                new Actor(ActorKind.Script, "script-1"),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(4)))));

        Assert.Null(dispatcher.ActiveOperation);
    }

    [Fact]
    public async Task Dispatch_CancelCommand_ReportsAsynchronousCancellationResult()
    {
        await using var game = new StubGame();
        var dispatcher = new TerminalCommandDispatcher(game);
        var completion = new TaskCompletionSource<TerminalOutputEntry>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.OutputProduced += entry =>
        {
            if (entry.Text == "Canceled 2 terminal-owned operation(s).")
                completion.TrySetResult(entry);
        };

        var result = dispatcher.Dispatch("cancel");

        Assert.Contains(result.Output, entry =>
            entry.Text == "Cancellation requested for terminal-owned operations.");
        var output = await completion.Task.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        Assert.Equal(TerminalOutputKind.System, output.Kind);
        Assert.IsType<CancelOwnedOperationsCommand>(game.LastCommand);
        Assert.Equal(ActorKind.Terminal, game.LastActor?.Kind);
    }

    [Fact]
    public async Task Dispatch_ClearCommand_ReturnsClearResult()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("clear");

        Assert.True(result.ClearOutput);
        Assert.Empty(result.Output);
    }

    private static Game CreateGame(decimal playerMoney = 0)
    {
        var network = new Network();
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true));

        return new Game(
            new GameState(new Player(playerMoney), network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance);
    }

    private sealed class TestObservable<T> : IObservable<T>
    {
        private readonly List<IObserver<T>> observers = [];

        public IDisposable Subscribe(IObserver<T> observer)
        {
            observers.Add(observer);
            return new TestSubscription(() => observers.Remove(observer));
        }

        public void Publish(T value)
        {
            foreach (var observer in observers.ToArray())
                observer.OnNext(value);
        }
    }

    private sealed class TestSubscription(Action dispose) : IDisposable
    {
        private Action? disposeAction = dispose;
        public void Dispose() => Interlocked.Exchange(ref disposeAction, null)?.Invoke();
    }

    private sealed class StubGame : IGame
    {
        private readonly TaskCompletionSource<CommandResult<HackResult>> hackCompletion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public GameView Current { get; } = new(
            0,
            ImmutableArray<GameServerView>.Empty,
            ImmutableArray<GameOperationView>.Empty);

        private readonly TestObservable<GameView> views = new();

        public IObservable<GameView> Views => views;

        public void PublishView(GameView view) => views.Publish(view);

        public IObservable<GameEvent> Events => null!;

        public GameClock Clock { get; } = new();

        public ICommand? LastCommand { get; private set; }

        public Actor? LastActor { get; private set; }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            LastCommand = command;
            LastActor = actor;

            if (command is HackCommand)
                return (Task<CommandResult<TResult>>)(object)hackCompletion.Task;

            if (command is CancelOwnedOperationsCommand)
                return Task.FromResult(CommandResult<TResult>.Success((TResult)(object)2));

            throw new InvalidOperationException($"Unexpected command: {command.GetType().Name}");
        }

        public void CompleteHack(HackResult result) =>
            hackCompletion.SetResult(CommandResult<HackResult>.Success(result));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
