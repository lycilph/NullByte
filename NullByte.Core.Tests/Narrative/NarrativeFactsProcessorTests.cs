using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Narrative;

public sealed class NarrativeFactsProcessorTests
{
    [Fact]
    public void Process_MatchingFact_QueuesRenderedDelivery()
    {
        var definition = CreateEvent(message: "Hack on {targetHostname}: {succeeded}");
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var processor = CreateProcessor(definition, queue);
        var context = CreateContext();

        processor.Process(CreateState(), [new HackCompletedFact("n00dles", true, 250m, 1.2)], context);

        var delivery = Assert.Single(queue.Pending);
        Assert.Equal("Hack on n00dles: true", delivery.Message);
    }

    [Fact]
    public void Process_ArrayPlaceholder_RendersCommaSeparatedHostnames()
    {
        var definition = new NarrativeEvent(
            "event.scan",
            "act1",
            "network",
            GameFactIds.ServersDiscovered,
            null,
            "Discovered hosts: {hostnames}",
            NarrativeDeliveryScope.Run,
            [],
            null);
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var processor = new NarrativeFactsProcessor(
            new NarrativeCatalog([definition], [], []),
            queue,
            new CapabilityAvailability(ProgramCatalog.Empty));

        processor.Process(
            CreateState(),
            [new ServersDiscoveredFact(
            [
                new DiscoveredServer(Guid.NewGuid(), "n00dles"),
                new DiscoveredServer(Guid.NewGuid(), "foodnstuff")
            ])],
            CreateContext());

        Assert.Equal("Discovered hosts: n00dles, foodnstuff", Assert.Single(queue.Pending).Message);
    }

    [Fact]
    public void Process_FactFilterDoesNotMatch_DoesNotQueueDelivery()
    {
        var filter = new FactPayloadFilter(
            "succeeded",
            FactPayloadFilterOperator.Equals,
            System.Text.Json.JsonDocument.Parse("false").RootElement.Clone());
        var definition = CreateEvent(filters: [filter]);
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(definition, queue).Process(
            CreateState(),
            [new HackCompletedFact("n00dles", true, 250m, 1.2)],
            CreateContext());

        Assert.Empty(queue.Pending);
    }

    [Fact]
    public void Process_FreeplayMode_SuppressesTutorialNarrativeEvents()
    {
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(CreateEvent(), queue).Process(
            CreateState(ProgressionMode.Freeplay),
            [new HackCompletedFact("n00dles", true, 250m, 1.2)],
            CreateContext());

        Assert.Empty(queue.Pending);
    }

    [Fact]
    public void Process_UnmetMilestoneRequirement_DoesNotQueueDeliveryInFreeplay()
    {
        var definition = CreateEvent(requirements: new MilestoneCompletedGameCondition("milestone.root"));
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(definition, queue).Process(
            CreateState(ProgressionMode.Freeplay),
            [new HackCompletedFact("n00dles", true, 250m, 1.2)],
            CreateContext());

        Assert.Empty(queue.Pending);
    }

    [Fact]
    public void Process_CompletedMilestoneRequirement_QueuesDeliveryAfterProgression()
    {
        var definition = CreateEvent(requirements: new MilestoneCompletedGameCondition("milestone.root"));
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var state = CreateState();
        state.Progression.CompleteMilestone("milestone.root");

        CreateProcessor(definition, queue).Process(
            state,
            [new HackCompletedFact("n00dles", true, 250m, 1.2)],
            CreateContext());

        Assert.Single(queue.Pending);
    }

    [Fact]
    public void CompositeProcessor_ProcessesProgressionBeforeNarrativeEvents()
    {
        var milestone = new ProgressionMilestone(
            "milestone.hack",
            "Complete a hack",
            "Complete a hack.",
            GameFactIds.HackCompleted,
            [],
            []);
        var progressionCatalog = new GameplayProgressionCatalog([], [], [milestone]);
        var state = CreateState();
        var queue = new NarrativeDeliveryQueue(state.Progression.RunId);
        var definition = CreateEvent(
            requirements: new MilestoneCompletedGameCondition("milestone.hack"),
            milestoneId: "milestone.hack");
        var processor = new CompositeFactsProcessor(
            new ProgressionFactsProcessor(progressionCatalog),
            CreateProcessor(definition, queue));

        processor.Process(
            state,
            [new HackCompletedFact("n00dles", true, 250m, 1.2)],
            CreateContext());

        Assert.True(state.Progression.HasCompletedMilestone("milestone.hack"));
        Assert.Single(queue.Pending);
    }

    private static NarrativeFactsProcessor CreateProcessor(NarrativeEvent definition, NarrativeDeliveryQueue queue) =>
        new(
            new NarrativeCatalog([definition], [], []),
            queue,
            new CapabilityAvailability(ProgramCatalog.Empty));

    private static NarrativeEvent CreateEvent(
        string message = "A hack completed.",
        ImmutableArray<FactPayloadFilter> filters = default,
        GameCondition? requirements = null,
        string? milestoneId = null) =>
        new(
            "event.hack",
            "act1",
            "gameplay",
            GameFactIds.HackCompleted,
            milestoneId,
            message,
            NarrativeDeliveryScope.Run,
            filters.IsDefault ? [] : filters,
            requirements);

    private static GameState CreateState(ProgressionMode mode = ProgressionMode.Tutorial) =>
        new(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch,
            progression: new GameProgressionState(mode));

    private static GameTickContext CreateContext() => new(factory => factory(0));
}
