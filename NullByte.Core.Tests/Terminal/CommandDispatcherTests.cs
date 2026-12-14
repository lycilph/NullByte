using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Lifecycle;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;
using ICommand = NullByte.Core.GameRuntime.Commands.ICommand;

namespace NullByte.Core.Tests.Terminal;

public sealed class CommandDispatcherTests
{
    [Fact]
    public async Task Dispatch_HelpCommand_ListsSupportedGameCommands()
    {
        await using var game = CreateGame();
        var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("help");

        Assert.False(result.ClearOutput);
        Assert.Contains(result.Output, entry => entry.Text == "Available commands:");
        Assert.Contains(result.Output, entry => entry.Text.Contains("scan"));
        Assert.Contains(result.Output, entry => entry.Text.Contains("cancel"));
        Assert.DoesNotContain(result.Output, entry => entry.Text.Contains("analyze [hostname]"));
        Assert.DoesNotContain(result.Output, entry => entry.Text.Contains("connect <hostname>"));
        Assert.DoesNotContain(result.Output, entry => entry.Text.TrimStart().StartsWith("home", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Output, entry => entry.Text.TrimStart().StartsWith("hack", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Output, entry => entry.Text.Contains("network"));
    }

    [Fact]
    public async Task Dispatch_HelpCommand_ShowsAliasesAfterDescriptions()
    {
        await using var game = CreateGame();
        using var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("help");

        var exitLine = Assert.Single(result.Output, entry => entry.Text.TrimStart().StartsWith("exit", StringComparison.Ordinal));
        var clearLine = Assert.Single(result.Output, entry => entry.Text.TrimStart().StartsWith("clear", StringComparison.Ordinal));
        Assert.EndsWith("Exits the game. [quit, bye]", exitLine.Text.Trim(), StringComparison.Ordinal);
        Assert.EndsWith("Clear the terminal output. [cls]", clearLine.Text.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dispatch_LockedCommands_AreHiddenAndTreatedAsUnknown()
    {
        await using var game = CreateGame();
        using var dispatcher = CreateDispatcher(game);

        var help = dispatcher.Dispatch("help");
        var locked = dispatcher.Dispatch("nuke");

        Assert.DoesNotContain(help.Output, entry => entry.Text.Contains("nuke", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Unknown command: nuke", locked.Output[0].Text);
    }

    [Fact]
    public async Task Dispatch_UnknownCommandBeforeHostControlsUnlock_RefersToStatus()
    {
        await using var game = new StubGame(["player.inspect"]);
        using var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("hack");

        Assert.Equal("Unknown command: hack", result.Output[0].Text);
        Assert.Equal("Type 'status' to inspect your current state.", result.Output[1].Text);
    }

    [Fact]
    public async Task Dispatch_StatusCommand_ReportsCurrentGameSnapshotAndClock()
    {
        await using var game = CreateGame(playerMoney: 125);

        var result = CreateDispatcher(game).Dispatch("status");

        Assert.Contains(result.Output, entry => entry.Text == "Player funds: $125");
        Assert.Contains(result.Output, entry => entry.Text == "Discovered servers: 1");
        Assert.Contains(result.Output, entry => entry.Text == "Skills:");
        Assert.Contains(result.Output, entry => entry.Text == "  Hacking: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "  Strength: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "  Defense: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "  Dexterity: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "  Agility: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "  Charisma: 1 (XP: 0)");
        Assert.Contains(result.Output, entry => entry.Text == "Game speed: 1x");
        Assert.Contains(result.Output, entry => entry.Text == "Active operations: 0");
    }

    [Fact]
    public async Task Dispatch_StatusCommand_ReportsAccumulatedSkillExperience()
    {
        await using var game = CreateGame(hackingExperience: 1250);

        var result = CreateDispatcher(game).Dispatch("status");

        Assert.Contains(result.Output, entry =>
            entry.Text == $"  Hacking: 39 (XP: {1250d:N0})");
    }

    [Fact]
    public async Task Dispatch_AfterSessionReplacement_UsesNewGame()
    {
        var original = CreateGame(playerMoney: 10);
        var replacement = CreateGame(playerMoney: 250);
        await using var session = new GameSession(original);
        using var dispatcher = new CommandDispatcher(session, CreateRegistry());

        await session.ReplaceAsync(replacement);

        var result = dispatcher.Dispatch("status");

        Assert.Contains(result.Output, entry => entry.Text == "Player funds: $250");
    }

    [Fact]
    public async Task Dispatch_NetworkCommand_IsNoLongerRegistered()
    {
        await using var game = CreateGame();

        var result = CreateDispatcher(game).Dispatch("network");

        Assert.Equal("Unknown command: network", result.Output[0].Text);
    }

    [Fact]
    public async Task Dispatch_HackCommandWithNoArguments_SubmitsCurrentServerCommand()
    {
        await using var game = new StubGame();
        var result = CreateDispatcher(game).Dispatch("hack");

        Assert.Contains(result.Output, entry => entry.Text == "Initiating hack against the current server...");
        Assert.IsType<HackCommand>(game.LastCommand);
    }

    [Fact]
    public async Task Dispatch_HackCommandWithArguments_ReturnsUsage()
    {
        await using var game = new StubGame();
        var result = CreateDispatcher(game).Dispatch("hack foodnstuff");

        Assert.Contains(result.Output, entry => entry.Text == "Usage: hack");
        Assert.Null(game.LastCommand);
    }
    [Fact]
    public async Task Dispatch_PortOpeningAndNukeCommands_UseCurrentServerWithoutArguments()
    {
        foreach (var commandName in new[] { "brutessh", "ftpcrack", "relaysmtp", "httpworm", "sqlinject", "nuke" })
        {
            await using var game = new StubGame();
            var result = CreateDispatcher(game).Dispatch(commandName);

            Assert.NotEmpty(result.Output);
            Assert.NotNull(game.LastCommand);
            Assert.True(game.LastCommand is OpenServerPortCommand or NukeCommand);

            await using var invalidGame = new StubGame();
            var invalid = CreateDispatcher(invalidGame).Dispatch(commandName + " foodnstuff");
            Assert.Contains(invalid.Output, entry => entry.Text == $"Usage: {commandName}");
            Assert.Null(invalidGame.LastCommand);
        }
    }

    [Fact]
    public async Task Dispatch_EditCommand_ReturnsEditorPathForQuotedVirtualPath()
    {
        await using var game = new StubGame();
        using var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("edit \"scripts/my file.cs\"");

        Assert.Empty(result.Output);
        Assert.Equal("scripts/my file.cs", result.OpenEditorPath);
    }

    [Fact]
    public async Task Dispatch_EditCommandWithoutPath_ReturnsUsage()
    {
        await using var game = new StubGame();
        var result = CreateDispatcher(game).Dispatch("edit");

        Assert.Contains(result.Output, entry => entry.Text == "Usage: edit <filename>");
    }

    [Fact]
    public async Task Dispatch_MalformedQuotedInput_ReturnsParseErrorWithoutSubmittingCommand()
    {
        await using var game = new StubGame();
        var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("hack \"backup server");

        Assert.Contains(result.Output, entry =>
            entry.Text.Contains("double quoted argument is not closed", StringComparison.Ordinal));
        Assert.Null(game.LastCommand);
    }

    [Fact]
    public async Task Dispatch_WhitespaceOnlyInput_ReturnsNoOutput()
    {
        await using var game = CreateGame();

        var result = CreateDispatcher(game).Dispatch("  \t ");

        Assert.False(result.ClearOutput);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task Dispatch_HackCommand_ReportsAsynchronousCompletion()
    {
        await using var game = new StubGame();
        var dispatcher = CreateDispatcher(game);
        var completion = new TaskCompletionSource<TerminalOutputEntry>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.OutputProduced += entry =>
        {
            if (entry.Text.StartsWith("Hack against foodnstuff succeeded.", StringComparison.Ordinal))
                completion.TrySetResult(entry);
        };

        var result = dispatcher.Dispatch("hack");

        var initiation = Assert.Single(result.Output, entry =>
            entry.Text == "Initiating hack against the current server...");
        Assert.Equal(TerminalOutputKind.System, initiation.Kind);
        Assert.Contains(result.Output, entry => entry.Text == "Initiating hack against the current server...");
        Assert.Equal(ActorKind.Terminal, game.LastActor?.Kind);
        game.CompleteHack(new HackResult(true, 250m, 1.2, "foodnstuff"));

        var output = await completion.Task.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        Assert.Equal(
            "Hack against foodnstuff succeeded. $250 transferred.",
            output.Text);
        Assert.Equal(TerminalOutputKind.System, output.Kind);
    }

    [Fact]
    public async Task GameDynamicViewChanged_TerminalOwnedOperation_ProjectsProgress()
    {
        await using var game = new StubGame();
        var dispatcher = CreateDispatcher(game);

        dispatcher.Dispatch("hack");
        game.PublishView(new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray.Create(new GameOperationView(
                "operation-1",
                "hack",
                "current server",
                new Actor(ActorKind.Terminal, ""),
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(4)))));

        Assert.Equal("hack", dispatcher.ActiveOperation?.Type);
        Assert.Equal("current server", dispatcher.ActiveOperation?.Target);
        Assert.Equal(0.25, dispatcher.ActiveOperation?.Progress);
    }

    [Fact]
    public async Task GameDynamicViewChanged_ScriptOwnedOperation_DoesNotBlockTerminal()
    {
        await using var game = new StubGame();
        var dispatcher = CreateDispatcher(game);

        dispatcher.Dispatch("hack");
        game.PublishView(new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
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
        var dispatcher = CreateDispatcher(game);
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

        var result = CreateDispatcher(game).Dispatch("clear");

        Assert.True(result.ClearOutput);
        Assert.Empty(result.Output);
    }


    [Fact]
    public async Task Dispatch_ExitCommand_RequestsShutdownAndReportsStatus()
    {
        await using var game = CreateGame();
        var applicationLifetime = new RecordingApplicationLifetime();
        using var dispatcher = new CommandDispatcher(
            game,
            CommandRegistryFactory.CreateDefault(applicationLifetime));

        var result = dispatcher.Dispatch("exit");

        Assert.Equal(1, applicationLifetime.RequestCount);
        var output = Assert.Single(result.Output);
        Assert.Equal("Shutting down...", output.Text);
        Assert.Equal(TerminalOutputKind.System, output.Kind);
    }

    [Fact]
    public async Task Dispatch_ExitAlias_RequestsShutdown()
    {
        await using var game = CreateGame();
        var applicationLifetime = new RecordingApplicationLifetime();
        using var dispatcher = new CommandDispatcher(
            game,
            CommandRegistryFactory.CreateDefault(applicationLifetime));

        var result = dispatcher.Dispatch("quit");

        Assert.Equal(1, applicationLifetime.RequestCount);
        Assert.Contains(result.Output, entry => entry.Text == "Shutting down...");
    }

    [Fact]
    public async Task Dispatch_ExitCommandWithArguments_ReturnsUsageWithoutRequestingShutdown()
    {
        await using var game = CreateGame();
        var applicationLifetime = new RecordingApplicationLifetime();
        using var dispatcher = new CommandDispatcher(
            game,
            CommandRegistryFactory.CreateDefault(applicationLifetime));

        var result = dispatcher.Dispatch("exit now");

        Assert.Equal(0, applicationLifetime.RequestCount);
        Assert.Contains(result.Output, entry => entry.Text == "Usage: exit");
    }

    [Fact]
    public async Task Dispatch_HelpCommand_IncludesExitCommand()
    {
        await using var game = CreateGame();
        using var dispatcher = CreateDispatcher(game);

        var result = dispatcher.Dispatch("help");

        Assert.Contains(result.Output, entry => entry.Text.Contains("exit", StringComparison.Ordinal));
    }

    private static CommandDispatcher CreateDispatcher(IGame game) =>
        new(game, CreateRegistry());

    private static CommandRegistry CreateRegistry() =>
        CommandRegistryFactory.CreateDefault(new RecordingApplicationLifetime());

    private sealed class RecordingApplicationLifetime : IApplicationLifetime
    {
        public int RequestCount { get; private set; }

        public void RequestShutdown() => RequestCount++;
    }

    private static Game CreateGame(decimal playerMoney = 0, double hackingExperience = 0)
    {
        var network = new Network();
        var home = new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(home);

        var player = new Player(playerMoney, home.Id);
        player.Skills.AddExperience(SkillKind.Hacking, hackingExperience);

        var capabilities = new[]
        {
            new ProgressionCapability("player.inspect", "Inspect player", "Inspect player status.", true, null),
            new ProgressionCapability("host.controls", "Host controls", "Use host controls.", true, null),
            new ProgressionCapability("player.profile", "Player profile", "Inspect player profile.", true, null),
            new ProgressionCapability("network.scan", "Network scan", "Scan the network.", true, null),
            new ProgressionCapability("network.analyze", "Network analysis", "Analyze hosts.", false, null),
            new ProgressionCapability("network.connect", "Network connection", "Connect to hosts.", false, null),
            new ProgressionCapability("server.root-access", "Root access", "Gain root access.", false, null),
            new ProgressionCapability("server.operations", "Server operations", "Operate on servers.", false, null),
            new ProgressionCapability("server.backdoor", "Backdoor", "Install backdoors.", false, null)
        };
        var capabilityAvailability = new CapabilityAvailability(
            new ProgramCatalog([], new GameplayProgressionCatalog(capabilities.ToImmutableArray(), [], [])));

        return new Game(
            new GameState(player, network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            activityCatalog: ActivityCatalog.Empty,
            capabilityAvailability: capabilityAvailability);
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

        public GameDynamicView Current { get; }

        public StubGame(IReadOnlyList<string>? availableCapabilities = null)
        {
            Current = new GameDynamicView(
                0,
                0,
                ImmutableDictionary<string, double>.Empty,
                ImmutableDictionary<string, int>.Empty,
                ImmutableArray<GameOperationView>.Empty)
            {
                AvailableCapabilityIds = (availableCapabilities ??
                [
                    "player.inspect", "host.controls", "player.profile",
                    "network.scan", "network.analyze", "network.connect",
                    "server.root-access", "server.operations", "server.backdoor",
                    "files.navigation", "files.read", "files.manage",
                    "scripts.execute", "scripts.inspect", "scripts.control",
                    "tool.network-map", "port.ssh", "port.ftp", "port.smtp",
                    "port.http", "port.sql", "action.nuke"
                ]).ToImmutableArray()
            };
        }

        private readonly TestObservable<GameDynamicView> views = new();

        public IObservable<GameDynamicView> Views => views;

        public void PublishView(GameDynamicView view) => views.Publish(view);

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

            if (command is OpenServerPortCommand)
                return Task.FromResult(CommandResult<TResult>.Rejected("test", "test"));

            if (command is NukeCommand)
                return Task.FromResult(CommandResult<TResult>.Rejected("test", "test"));

            throw new InvalidOperationException($"Unexpected command: {command.GetType().Name}");
        }

        public void CompleteHack(HackResult result) =>
            hackCompletion.SetResult(CommandResult<HackResult>.Success(result));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
