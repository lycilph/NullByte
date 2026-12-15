using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class TimedHackCompletionTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task HackCommand_UnsuccessfulAttempt_PublishesCompletionFactAndEventWithoutReward()
    {
        var timeProvider = new ManualTimeProvider();
        var state = CreateState();
        state.Progression.MarkHackAttemptResolved();
        var registry = CreateRegistry(
            TestBalance(),
            new FixedRandomSource(0.99));
        var factsProcessor = new RecordingFactsProcessor();
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            factsProcessor: factsProcessor,
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);
        var observer = new HackEventObserver();
        using var subscription = game.Events.Subscribe(observer);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        var result = await hackTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var gameEvent = await observer.Received.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.False(result.Value.Succeeded);
        Assert.Equal(0m, result.Value.MoneyTransferred);
        Assert.Equal(0m, game.Current.PlayerMoney);
        var targetDetails = await GetTargetDetailsAsync(game);
        Assert.Equal(500m, targetDetails.Money);
        Assert.Equal(1d, targetDetails.Security, 10);
        Assert.Equal(new[] { "server.hack-completed" }, factsProcessor.FactIds);
        var hackEvent = Assert.IsType<HackCompletedEvent>(gameEvent);
        Assert.Equal(1, hackEvent.Sequence);
        Assert.Equal("target", hackEvent.TargetHostname);
        Assert.False(hackEvent.Succeeded);
        Assert.Equal(0m, hackEvent.MoneyTransferred);
    }

    [Fact]
    public async Task HackCommand_FirstResolvedAttemptIsGuaranteed_SecondUsesNormalChance()
    {
        var timeProvider = new ManualTimeProvider();
        var state = CreateState();
        var registry = CreateRegistry(TestBalance(), new FixedRandomSource(0.99));
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var firstTask = game.SubmitAsync(new HackCommand(), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var first = await firstTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(first.Value!.Succeeded);
        Assert.True(state.Progression.HasResolvedHackAttempt);

        var secondTask = game.SubmitAsync(new HackCommand(), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        // The first successful hack raises server security, slightly increasing the next hack's duration.
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var second = await secondTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(second.IsSuccess);
        Assert.False(second.Value!.Succeeded);
    }

    [Fact]
    public async Task HackCommand_RespectsPauseAndGameSpeed_WhenAdvancingTimedOperation()
    {
        var timeProvider = new ManualTimeProvider();
        var registry = CreateRegistry(
            TestBalance(),
            new FixedRandomSource(0));
        await using var game = new Game(
            CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        game.Clock.Pause();
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.False(hackTask.IsCompleted);
        Assert.Equal(TimeSpan.Zero, game.Current.Operations.Single().Elapsed);

        game.Clock.Resume();
        game.Clock.SetSpeedMultiplier(2);
        timeProvider.Advance(TimeSpan.FromMilliseconds(500));
        await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        var result = await hackTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.Succeeded);
        Assert.Equal(TimeSpan.FromSeconds(1), game.Clock.SimulationTime);
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task CancelOperationCommand_AfterCompletion_DoesNotUndoCompletedHack()
    {
        var timeProvider = new ManualTimeProvider();
        var registry = CreateRegistry(
            TestBalance(),
            new FixedRandomSource(0));
        registry.Register<CancelOperationCommand, bool>(new CancelOperationCommandHandler());
        await using var game = new Game(
            CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        var operationId = game.Current.Operations.Single().Id;
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        var completed = await hackTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var cancel = await game.SubmitAsync(
            new CancelOperationCommand(operationId),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(completed.IsSuccess);
        Assert.True(completed.Value!.Succeeded);
        Assert.Equal(CommandResultStatus.Rejected, cancel.Status);
        Assert.True(game.Current.PlayerMoney > 0);
        var targetDetails = await GetTargetDetailsAsync(game);
        Assert.Equal(500m - game.Current.PlayerMoney, targetDetails.Money);
    }

    [Fact]
    public async Task CancelOperationCommand_CanceledHack_ProducesNoCompletionFactOrEvent()
    {
        var registry = CreateRegistry(
            TestBalance(),
            new FixedRandomSource(0));
        registry.Register<CancelOperationCommand, bool>(new CancelOperationCommandHandler());
        var factsProcessor = new RecordingFactsProcessor();
        var state = CreateState();
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            factsProcessor: factsProcessor, activityCatalog: ActivityCatalog.Empty);
        var observer = new HackEventObserver();
        using var subscription = game.Events.Subscribe(observer);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        var operationId = game.Current.Operations.Single().Id;

        var cancel = await game.SubmitAsync(
            new CancelOperationCommand(operationId),
            Terminal,
            TestContext.Current.CancellationToken);
        var hack = await hackTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(cancel.IsSuccess);
        Assert.True(cancel.Value);
        Assert.Equal("operation-canceled", hack.Code);
        Assert.False(state.Progression.HasResolvedHackAttempt);
        Assert.Empty(factsProcessor.FactIds);
        Assert.False(observer.Received.Task.IsCompleted);
    }

    private static GameQueryHandlerRegistry CreateQueryHandlers()
    {
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());
        return queries;
    }

    private static async Task<ServerDetailsView> GetTargetDetailsAsync(Game game)
    {
        var network = await game.QueryAsync(
            new GetNetworkOverviewQuery(),
            TestContext.Current.CancellationToken);
        var target = Assert.Single(network.DiscoveredServers, server => server.Hostname == "target");
        return await game.QueryAsync(
            new GetServerDetailsQuery(target.Id),
            TestContext.Current.CancellationToken)
            ?? throw new InvalidOperationException("The discovered target server was not found.");
    }

    private static GameState CreateState()
    {
        var network = new Network();
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "target",
            money: 500,
            maximumMoney: 1_000,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true));
        var player = new Player(0, network.Servers.First().Id);
        foreach (var server in network.Servers)
            player.DiscoverServer(server.Id);
        return new GameState(player, network, DateTimeOffset.UtcNow);
    }

    private static CommandHandlerRegistry CreateRegistry(
        BalanceConfig balance,
        IRandomSource randomSource)
    {
        var registry = new CommandHandlerRegistry();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        registry.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, new ServerActionMechanics(formulas, randomSource.NextDouble)));
        registry.Register<PingCommand, int>(new PingHandler());
        return registry;
    }

    private static BalanceConfig TestBalance() => new()
    {
        HackTimeMultiplier = 1,
        HackDifficultyFactor = 1,
        HackDifficultyBase = 0,
        HackSkillBase = 0
    };

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(
            PingCommand command,
            GameState state,
            CommandContext context) => CommandResult<int>.Success(1);
    }

    private sealed class RecordingFactsProcessor : IFactsProcessor
    {
        public IReadOnlyList<string> FactIds { get; private set; } = [];

        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context) =>
            FactIds = FactIds.Concat(facts.Select(fact => fact.Id)).ToArray();
    }

    private sealed class HackEventObserver : IObserver<GameEvent>
    {
        public TaskCompletionSource<GameEvent> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
            if (value is HackCompletedEvent)
                Received.TrySetResult(value);
        }

        public void OnError(Exception error) => Received.TrySetException(error);

        public void OnCompleted()
        {
            if (!Received.Task.IsCompleted)
                Received.TrySetException(new InvalidOperationException("The event stream completed before the hack event was published."));
        }
    }
}
