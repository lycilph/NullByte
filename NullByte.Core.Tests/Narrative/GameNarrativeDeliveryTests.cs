using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.Narrative;

public sealed class GameNarrativeDeliveryTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task Game_QueuesDeliveryExposesItAndPersistsAcknowledgement()
    {
        var state = new GameState(
            new Player(1_000m),
            new Network(),
            DateTimeOffset.UnixEpoch);
        var queue = new NarrativeDeliveryQueue(state.Progression.RunId);
        var definition = new NarrativeEvent(
            "event.hack",
            "act1",
            "gameplay",
            GameFactIds.HackCompleted,
            null,
            "Hack completed on {targetHostname}.",
            NarrativeDeliveryScope.Run,
            [],
            null);
        var processor = new NarrativeFactsProcessor(
            new NarrativeCatalog([definition], [], []),
            queue,
            new CapabilityAvailability(ProgramCatalog.Empty));
        var handlers = new CommandHandlerRegistry();
        handlers.Register<EmitHackFactCommand, bool>(new EmitHackFactCommandHandler());
        handlers.Register<AcknowledgeNarrativeDeliveryCommand, bool>(
            new AcknowledgeNarrativeDeliveryCommandHandler(queue));

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty,
            narrativeDeliveryQueue: queue);

        var emitted = await game.SubmitAsync(
            new EmitHackFactCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(emitted.IsSuccess);
        var delivery = Assert.Single(game.Current.PendingNarrativeDeliveries);
        Assert.Equal("Hack completed on n00dles.", delivery.Message);

        var pendingSave = await game.CaptureSaveSnapshotAsync(
            "nullbyte",
            "1",
            TestContext.Current.CancellationToken);
        Assert.Equal(delivery.Id, Assert.Single(pendingSave.PendingNarrativeDeliveries).Id);

        var acknowledged = await game.SubmitAsync(
            new AcknowledgeNarrativeDeliveryCommand(delivery.Id),
            new Actor(ActorKind.Ui, ""),
            TestContext.Current.CancellationToken);

        Assert.True(acknowledged.IsSuccess);
        Assert.Empty(game.Current.PendingNarrativeDeliveries);

        var acknowledgedSave = await game.CaptureSaveSnapshotAsync(
            "nullbyte",
            "1",
            TestContext.Current.CancellationToken);
        Assert.Contains(delivery.Id, acknowledgedSave.AcknowledgedNarrativeDeliveryIds);
    }

    [Fact]
    public async Task TimedAnalyzeAndHackOperations_QueueTheirNarrativeDeliveries()
    {
        var timeProvider = new ManualTimeProvider();
        var home = new Server(ServerId.New(), "home", 0, 0, 1, 1, 8, hasRootAccess: true);
        var target = new Server(
            ServerId.New(), "n00dles", 500m, 1_000m, 1, 1, 8,
            hasRootAccess: true);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        network.Connect(home.Id, target.Id);
        var player = new Player(0m, home.Id);
        player.DiscoverServer(target.Id);
        var state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        var queue = new NarrativeDeliveryQueue(state.Progression.RunId);
        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 1,
            HackDifficultyFactor = 1,
            HackDifficultyBase = 0,
            HackSkillBase = 0,
            HackChanceSkillFactor = 100,
            HackBalanceFactor = 1
        };
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var succeededFilter = new FactPayloadFilter(
            "succeeded",
            FactPayloadFilterOperator.Equals,
            System.Text.Json.JsonDocument.Parse("true").RootElement.Clone());
        var catalog = new NarrativeCatalog(
        [
            new NarrativeEvent(
                "event.analysis", "act1", "network", GameFactIds.ServerAnalyzed,
                null, "Analysis complete: {hostname}.", NarrativeDeliveryScope.Run, [], null),
            new NarrativeEvent(
                "event.hack", "act1", "network", GameFactIds.HackCompleted,
                null, "Hack complete: {targetHostname}; transferred {moneyTransferred}.",
                NarrativeDeliveryScope.Run,
                [succeededFilter],
                null)
        ],
        [], []);
        var processor = new NarrativeFactsProcessor(catalog, queue, new CapabilityAvailability(ProgramCatalog.Empty));
        var handlers = new CommandHandlerRegistry();
        handlers.Register<AnalyzeCommand, AnalyzeResult>(new AnalyzeCommandHandler());
        handlers.Register<HackCommand, HackResult>(
            new HackCommandHandler(formulas, new ServerActionMechanics(formulas, () => 0)));
        handlers.Register<PingCommand, int>(new PingHandler());

        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            factsProcessor: processor,
            activityCatalog: ActivityCatalog.Empty,
            narrativeDeliveryQueue: queue);

        var analysis = game.SubmitAsync(new AnalyzeCommand("n00dles"), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True((await analysis.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).IsSuccess);
        Assert.Equal("Analysis complete: n00dles.", Assert.Single(queue.Pending).Message);

        var hack = game.SubmitAsync(new HackCommand("n00dles"), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var hackResult = await hack.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(hackResult.IsSuccess);
        Assert.True(hackResult.Value!.Succeeded);
        Assert.Contains(queue.Pending, delivery =>
            delivery.Message.StartsWith("Hack complete: n00dles;", StringComparison.Ordinal));
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(PingCommand command, GameState state, CommandContext context) =>
            CommandResult<int>.Success(1);
    }

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed record EmitHackFactCommand : ICommand<bool>;

    private sealed class EmitHackFactCommandHandler : ICommandHandler<EmitHackFactCommand, bool>
    {
        public CommandResult<bool> Handle(
            EmitHackFactCommand command,
            GameState state,
            CommandContext context)
        {
            context.PublishFact(new HackCompletedFact("n00dles", true, 250m, 1.2));
            return CommandResult<bool>.Success(true);
        }
    }
}
