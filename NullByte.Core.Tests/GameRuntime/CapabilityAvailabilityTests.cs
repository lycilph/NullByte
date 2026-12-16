using NullByte.Core.Conditions;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class CapabilityAvailabilityTests
{
    [Fact]
    public void IsAvailable_Freeplay_GrantsEveryDefinedCapability()
    {
        var availability = new CapabilityAvailability(CreateCatalog());
        var state = CreateState(ProgressionMode.Freeplay);

        Assert.True(availability.IsAvailable(state, "tool.map"));
        Assert.True(availability.IsAvailable(state, "action.nuke"));
        Assert.False(availability.IsAvailable(state, "missing.capability"));
    }

    [Fact]
    public void IsConditionMet_FreeplayStillEvaluatesRequirementsWhilePurchasePolicyAllowsThem()
    {
        var availability = new CapabilityAvailability(CreateCatalog());
        var state = CreateState(ProgressionMode.Freeplay);
        var condition = new MilestoneCompletedGameCondition("milestone.root");

        Assert.False(availability.IsConditionMet(state, condition));
        Assert.True(availability.IsPurchaseConditionMet(state, condition));
    }

    [Fact]
    public void IsAvailable_InitiallyAvailableCapability_ReturnsTrue()
    {
        var catalog = CreateCatalog(capabilities:
        [
            new("tool.map", "Map", "View the network map.", true, null)
        ]);
        var availability = new CapabilityAvailability(catalog);

        Assert.True(availability.IsAvailable(CreateState(), "tool.map"));
    }

    [Fact]
    public void IsAvailable_OwnedProgramGrant_ReturnsTrue()
    {
        var catalog = CreateCatalog();
        var state = CreateState();
        state.Player.AddProgram("nuke");

        Assert.True(new CapabilityAvailability(catalog).IsAvailable(state, "action.nuke"));
    }

    [Fact]
    public void IsAvailable_CompletedMilestoneGrant_ReturnsTrue()
    {
        var catalog = CreateCatalog(milestones:
        [
            new("milestone.root", "Root", "Gain root access.", "server.root-access-gained", [], ["action.nuke"])
        ]);
        var state = CreateState();
        state.Progression.CompleteMilestone("milestone.root");

        Assert.True(new CapabilityAvailability(catalog).IsAvailable(state, "action.nuke"));
    }

    [Fact]
    public void IsAvailable_UnlockCondition_UsesSharedConditionEvaluator()
    {
        var catalog = CreateCatalog(capabilities:
        [
            new("tool.map", "Map", "View the network map.", false,
                new AllOfGameCondition(
                [
                    new ProgramOwnedGameCondition("nuke"),
                    new NotGameCondition(new MilestoneCompletedGameCondition("milestone.blocked"))
                ]))
        ]);
        var state = CreateState();
        state.Player.AddProgram("nuke");

        Assert.True(new CapabilityAvailability(catalog).IsAvailable(state, "tool.map"));

        state.Progression.CompleteMilestone("milestone.blocked");
        Assert.False(new CapabilityAvailability(catalog).IsAvailable(state, "tool.map"));
    }

    [Fact]
    public void IsAvailable_CyclicCapabilityCondition_DoesNotRecurseForever()
    {
        var catalog = CreateCatalog(capabilities:
        [
            new("tool.map", "Map", "View the network map.", false,
                new CapabilityAvailableGameCondition("action.nuke")),
            new("action.nuke", "NUKE", "Gain root access.", false,
                new CapabilityAvailableGameCondition("tool.map"))
        ]);

        Assert.False(new CapabilityAvailability(catalog).IsAvailable(CreateState(), "tool.map"));
    }


    [Fact]
    public void IsConditionMet_CompletedDialogueEntryAndCommittedChoice_UsesDialogueHistory()
    {
        var state = CreateState();
        state.DialogueHistory.CompleteEntry("topic.intro", isScene: false, ["reply.accept"]);
        var availability = new CapabilityAvailability(CreateCatalog());

        Assert.True(availability.IsConditionMet(state, new DialogueEntryCompletedGameCondition("topic.intro")));
        Assert.True(availability.IsConditionMet(state, new DialogueChoiceRecordedGameCondition("topic.intro", "reply.accept")));
        Assert.False(availability.IsConditionMet(state, new DialogueChoiceRecordedGameCondition("topic.intro", "reply.decline")));
    }

    [Fact]
    public void IsConditionMet_TentativeChoice_OnlyMatchesItsCurrentDialogueEntry()
    {
        var state = CreateState();
        var availability = new CapabilityAvailability(CreateCatalog());
        var context = new DialogueConditionContext("topic.current", ["reply.accept"]);
        var condition = new DialogueChoiceRecordedGameCondition("topic.current", "reply.accept");

        Assert.False(availability.IsConditionMet(state, condition));
        Assert.True(availability.IsConditionMet(state, condition, context));
        Assert.False(availability.IsConditionMet(
            state,
            new DialogueChoiceRecordedGameCondition("topic.other", "reply.accept"),
            context));
        Assert.False(state.DialogueHistory.IsEntryCompleted("topic.current"));
    }

    private static ProgramCatalog CreateCatalog(
        IEnumerable<ProgressionCapability>? capabilities = null,
        IEnumerable<ProgressionMilestone>? milestones = null) =>
        new(
            [new ProgramOffer("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"])],
            new GameplayProgressionCatalog(
                (capabilities ??
                [
                    new ProgressionCapability("tool.map", "Map", "View the network map.", false, null),
                    new ProgressionCapability("action.nuke", "NUKE", "Gain root access.", false, null)
                ]).ToImmutableArray(),
                [],
                (milestones ?? []).ToImmutableArray()));

    private static GameState CreateState(ProgressionMode mode = ProgressionMode.Tutorial) =>
        new(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch,
            progression: new GameProgressionState(mode));
}
