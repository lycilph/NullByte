using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Core.GameRuntime.Events;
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

namespace NullByte.Core.Tests.Narrative;

public sealed class DialogueSceneEligibilityFactsProcessorTests
{
    [Fact]
    public void Process_EligibleSceneWithNoFacts_QueuesOnceAndPublishesNotice()
    {
        var state = CreateState();
        var processor = CreateProcessor(CreateScene("scene.first", notice: "Incoming transmission."));
        var events = new List<GameEvent>();
        var context = CreateContext(events);

        processor.Process(state, [], context);
        processor.Process(state, [], context);

        Assert.True(state.DialogueHistory.IsScenePending("scene.first"));
        var sceneEvent = Assert.IsType<DialogueSceneBecamePendingEvent>(Assert.Single(events));
        Assert.Equal("scene.first", sceneEvent.SceneId);
        Assert.Equal("Incoming transmission.", sceneEvent.Notice);
    }

    [Fact]
    public void Process_UnmetRequirementThenSatisfied_QueuesSceneOnEmptyFactPass()
    {
        var state = CreateState();
        var processor = CreateProcessor(CreateScene(
            "scene.after-milestone",
            requirements: new MilestoneCompletedGameCondition("milestone.root")));
        var events = new List<GameEvent>();

        processor.Process(state, [], CreateContext(events));
        Assert.Empty(events);
        Assert.False(state.DialogueHistory.IsScenePending("scene.after-milestone"));

        state.Progression.CompleteMilestone("milestone.root");
        processor.Process(state, [], CreateContext(events));

        Assert.True(state.DialogueHistory.IsScenePending("scene.after-milestone"));
        Assert.IsType<DialogueSceneBecamePendingEvent>(Assert.Single(events));
    }

    [Fact]
    public void Process_CompletedScene_DoesNotQueueAgain()
    {
        var state = CreateState();
        state.DialogueHistory.MarkScenePending("scene.once");
        state.DialogueHistory.CompleteEntry("scene.once", isScene: true, ["reply.finish"]);
        var events = new List<GameEvent>();

        CreateProcessor(CreateScene("scene.once")).Process(state, [], CreateContext(events));

        Assert.Empty(events);
        Assert.False(state.DialogueHistory.IsScenePending("scene.once"));
    }

    [Fact]
    public void Process_Freeplay_DoesNotQueueScenes()
    {
        var state = CreateState(ProgressionMode.Freeplay);
        var events = new List<GameEvent>();

        CreateProcessor(CreateScene("scene.freeplay")).Process(state, [], CreateContext(events));

        Assert.Empty(events);
        Assert.False(state.DialogueHistory.IsScenePending("scene.freeplay"));
    }

    [Fact]
    public void CompositeProcessor_ProgressionMilestoneUnlocksSceneInSamePass()
    {
        var milestone = new ProgressionMilestone(
            "milestone.hack",
            "Complete a hack",
            "Complete a hack.",
            GameFactIds.HackCompleted,
            [],
            []);
        var state = CreateState();
        var events = new List<GameEvent>();
        var processor = new CompositeFactsProcessor(
            new ProgressionFactsProcessor(new GameplayProgressionCatalog([], [], [milestone])),
            CreateProcessor(CreateScene(
                "scene.unlocked",
                requirements: new MilestoneCompletedGameCondition("milestone.hack"))));

        processor.Process(state, [new HackCompletedFact("n00dles", true, 250m, 1.2)], CreateContext(events));

        Assert.True(state.Progression.HasCompletedMilestone("milestone.hack"));
        Assert.True(state.DialogueHistory.IsScenePending("scene.unlocked"));
        Assert.Contains(events, gameEvent => gameEvent is DialogueSceneBecamePendingEvent);
    }

    private static DialogueSceneEligibilityFactsProcessor CreateProcessor(params DialogueEntry[] entries) =>
        new(
            new NarrativeCatalog([], [], [.. entries]),
            new CapabilityAvailability(ProgramCatalog.Empty));

    private static DialogueEntry CreateScene(
        string id,
        string? notice = null,
        GameCondition? requirements = null) =>
        new(
            id,
            DialogueEntryKind.Scene,
            "act1",
            "system",
            id,
            "root",
            notice,
            requirements,
            []);

    private static GameState CreateState(ProgressionMode mode = ProgressionMode.Tutorial) =>
        new(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch,
            progression: new GameProgressionState(mode));

    private static GameTickContext CreateContext(ICollection<GameEvent> events) =>
        new(factory =>
        {
            var gameEvent = factory(0);
            events.Add(gameEvent);
            return gameEvent;
        });
}
