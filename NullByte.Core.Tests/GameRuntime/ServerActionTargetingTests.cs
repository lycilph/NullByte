using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

/// <summary>
/// Server actions accept an optional explicit hostname (used by scripts).
/// Terminal-style calls pass none and keep targeting the current server.
/// </summary>
public sealed class ServerActionTargetingTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public async Task HackCommand_ExplicitDiscoveredHostname_TransfersMoneyFromThatServer()
    {
        var timeProvider = new ManualTimeProvider();
        var state = CreateState(out _, out var target, out _, targetRooted: true);
        await using var game = CreateGame(state, timeProvider);

        var moneyBefore = target.Money;
        var hack = game.SubmitAsync(new HackCommand("target"), Terminal, TestContext.Current.CancellationToken);
        await WaitForOperationAsync(game, "hack");
        Assert.Equal("target", game.Current.Operations.Single().Target);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var result = await hack.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("target", result.Value!.TargetHostname);
        Assert.True(target.Money < moneyBefore);
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task HackCommand_UndiscoveredHostname_IsRejectedWithoutOperation()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new HackCommand("secret"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-discovered", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task HackCommand_UnknownHostname_IsRejectedWithoutOperation()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new HackCommand("no-such-server"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-found", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task HackCommand_WhitespaceHostname_IsRejectedServerNotFound()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new HackCommand("   "), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-found", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task HackCommand_ThreadsAboveCap_IsRejectedWithoutOperation()
    {
        var state = CreateState(out _, out _, out _, targetRooted: true);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new HackCommand("target", Threads: 1025), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("invalid-threads", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task OpenServerPortCommand_NumericPortName_IsRejectedUnknownPort()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new OpenServerPortCommand("1", "target"), Terminal, TestContext.Current.CancellationToken);
        var composite = await game.SubmitAsync(
            new OpenServerPortCommand("ssh, ftp", "target"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal("unknown-port", result.Code);
        Assert.Equal("unknown-port", composite.Code);
    }

    [Fact]
    public async Task HackCommand_ZeroThreads_IsRejectedWithoutOperation()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new HackCommand("target", Threads: 0), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("invalid-threads", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task GrowCommand_TwoThreads_GrowsMoreMoneyThanOneThread()
    {
        var timeProvider = new ManualTimeProvider();
        var state = CreateState(out _, out var target, out _, targetRooted: true);
        await using var game = CreateGame(state, timeProvider);

        var oneThread = await RunTimedAsync<GrowResult>(
            game, timeProvider, new GrowCommand("target", Threads: 1));
        target.SetMoney(500);
        var twoThreads = await RunTimedAsync<GrowResult>(
            game, timeProvider, new GrowCommand("target", Threads: 2));

        Assert.True(twoThreads.MoneyGrown > oneThread.MoneyGrown,
            $"Expected 2 threads ({twoThreads.MoneyGrown}) to grow more than 1 thread ({oneThread.MoneyGrown}).");
    }

    [Fact]
    public async Task SleepCommand_DurationElapses_CompletesOnlyAfterGameTimeAdvances()
    {
        var timeProvider = new ManualTimeProvider();
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, timeProvider);

        var sleep = game.SubmitAsync(
            new SleepCommand(TimeSpan.FromSeconds(1)), Terminal, TestContext.Current.CancellationToken);
        await WaitForOperationAsync(game, "sleep");
        Assert.False(sleep.IsCompleted);

        timeProvider.Advance(TimeSpan.FromSeconds(2));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var result = await sleep.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task SleepCommand_NonPositiveDuration_IsRejectedWithoutOperation()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new SleepCommand(TimeSpan.Zero), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("invalid-duration", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task NukeCommand_ExplicitHostname_GrantsRootToThatServer()
    {
        var player = new Player(0, null);
        var state = CreateState(out _, out var target, out _, player, targetRequiredPorts: 0);
        player.AddProgram("nuke");
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new NukeCommand("target"), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(target.HasRootAccess);
    }

    [Fact]
    public async Task OpenServerPortCommand_ExplicitHostname_OpensPortOnThatServer()
    {
        var player = new Player(0, null);
        var state = CreateState(out _, out var target, out _, player);
        player.AddProgram("brutessh");
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new OpenServerPortCommand("ssh", "target"), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("Ssh", result.Value!.Port);
        Assert.True(target.HasPortOpen(ServerPort.Ssh));
    }

    [Fact]
    public async Task OpenServerPortCommand_UnknownPortName_IsRejected()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var result = await game.SubmitAsync(
            new OpenServerPortCommand("telnet", "target"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("unknown-port", result.Code);
    }

    [Fact]
    public async Task GetServerDetailsByHostnameQuery_DiscoveredServer_ReturnsDetailsIncludingPorts()
    {
        var state = CreateState(out _, out var target, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var details = await ((IGameQueries)game).QueryAsync(
            new GetServerDetailsByHostnameQuery("target"), TestContext.Current.CancellationToken);

        Assert.NotNull(details);
        Assert.Equal(target.Id.Value, details!.Id);
        Assert.Equal(2, details.RequiredPorts);
        Assert.Contains("Ssh", details.SupportedPorts.ToArray());
        Assert.DoesNotContain("Ftp", details.OpenedPorts.ToArray());
    }

    [Fact]
    public async Task GetServerDetailsByHostnameQuery_UndiscoveredServer_ReturnsNull()
    {
        var state = CreateState(out _, out _, out _);
        await using var game = CreateGame(state, new ManualTimeProvider());

        var details = await ((IGameQueries)game).QueryAsync(
            new GetServerDetailsByHostnameQuery("secret"), TestContext.Current.CancellationToken);

        Assert.Null(details);
    }

    private static async Task<TResult> RunTimedAsync<TResult>(
        Game game, ManualTimeProvider timeProvider, ICommand<TResult> command)
    {
        // No operation polling: a later operation can complete from accumulated
        // backlog before a poll observes it. The FIFO ping below guarantees the
        // action command was processed (registration included) before time advances.
        var submission = game.SubmitAsync(command, Terminal, TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var result = await submission.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, $"Expected success but got {result.Code}: {result.Message}");
        return result.Value!;
    }

    private static async Task WaitForOperationAsync(Game game, string type)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!game.Current.Operations.Any(operation => operation.Type == type))
            await Task.Delay(1, timeout.Token);
    }

    private static Game CreateGame(GameState state, ManualTimeProvider timeProvider)
    {
        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 0.001,
            HackDifficultyFactor = 1,
            HackDifficultyBase = 1,
            HackSkillBase = 1,
            GrowDurationMultiplier = 1,
            WeakenDurationMultiplier = 1,
            BackdoorDurationMultiplier = 1,
        };
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var mechanics = new ServerActionMechanics(formulas, () => 0);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, mechanics));
        handlers.Register<GrowCommand, GrowResult>(new GrowCommandHandler(formulas, mechanics));
        handlers.Register<WeakenCommand, WeakenResult>(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register<SleepCommand, bool>(new SleepCommandHandler());
        handlers.Register<PingCommand, int>(new PingHandler());

        var catalog = new ProgramCatalog(
        [
            new("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"]),
            new("brutessh", "BruteSSH", "Open SSH.", 1_000m, ["port.ssh"]),
        ],
        new GameplayProgressionCatalog(
        [
            new("action.nuke", "NUKE", "Gain root access.", false, null),
            new("port.ssh", "SSH", "Open SSH ports.", false, null)
        ], [], []));
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(new SkillFormulas(balance), catalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(catalog));

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetServerDetailsByHostnameQueryHandler());

        return new Game(
            state, handlers, AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty);
    }

    private static GameState CreateState(out Server home, out Server target, out Server secret, Player? player = null, bool targetRooted = false, int targetRequiredPorts = 2)
    {
        home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, hasRootAccess: true);
        target = new Server(new ServerId(Guid.NewGuid()), "target", 500, 1_000, 1, 1, 8,
            hasRootAccess: false, baseDifficulty: 10, requiredHackingLevel: 1, growthParameter: 50,
            ports: [ServerPort.Ssh, ServerPort.Ftp], requiredPorts: targetRequiredPorts);
        secret = new Server(new ServerId(Guid.NewGuid()), "secret", 500, 1_000, 1, 1, 8,
            hasRootAccess: true, baseDifficulty: 10, requiredHackingLevel: 1, growthParameter: 50);

        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        network.AddServer(secret);
        network.Connect(home.Id, target.Id);

        // The player is connected to home; target is discovered; secret is not.
        // Hack/grow need root on target; nuke needs the opposite.
        player ??= new Player(0, home.Id);
        if (player.CurrentServerId is null)
        {
            player.DiscoverServer(home.Id);
            player.ConnectToServer(home.Id);
        }
        player.DiscoverServer(target.Id);
        if (targetRooted)
            target.GrantRootAccess();

        return new GameState(player, network, DateTimeOffset.UtcNow);
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(PingCommand command, GameState state, CommandContext context)
            => CommandResult<int>.Success(1);
    }
}
