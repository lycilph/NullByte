using NullByte.Core.Conditions;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.Narrative;

public sealed class GameNarrativeDeliveryTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "test");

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
            new Actor(ActorKind.Ui, "narrative"),
            TestContext.Current.CancellationToken);

        Assert.True(acknowledged.IsSuccess);
        Assert.Empty(game.Current.PendingNarrativeDeliveries);

        var acknowledgedSave = await game.CaptureSaveSnapshotAsync(
            "nullbyte",
            "1",
            TestContext.Current.CancellationToken);
        Assert.Contains(delivery.Id, acknowledgedSave.AcknowledgedNarrativeDeliveryIds);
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
