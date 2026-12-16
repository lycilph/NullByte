using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class CapabilityActorPolicyTests
{
    private static readonly Actor Ui = new(ActorKind.Ui, string.Empty);
    private static readonly Actor Script = new(ActorKind.Script, "script-1");

    [Fact]
    public void Evaluate_TutorialCapabilityNotGranted_RejectsPlayerCommand()
    {
        var policy = CreatePolicy();
        var state = CreateState();

        var result = policy.Evaluate(Ui, new ScanCommand(), state);

        Assert.False(result.IsAllowed);
        Assert.Equal("capability-not-available", result.Code);
    }

    [Fact]
    public void Evaluate_TutorialCapabilityGrantedByMilestone_AllowsPlayerCommand()
    {
        var policy = CreatePolicy();
        var state = CreateState(new GameProgressionState(
            ProgressionMode.Tutorial,
            completedMilestoneIds: ["tutorial.scan-unlocked"]));

        var result = policy.Evaluate(Ui, new ScanCommand(), state);

        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Evaluate_Freeplay_AllowsKnownCapabilityWithoutMilestone()
    {
        var policy = CreatePolicy();
        var state = CreateState(new GameProgressionState(ProgressionMode.Freeplay));

        var result = policy.Evaluate(Ui, new ScanCommand(), state);

        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Evaluate_MappedCapabilityNotDefined_RejectsPlayerCommand()
    {
        var policy = CreatePolicy(includeScanCapability: false);
        var state = CreateState();

        var result = policy.Evaluate(Ui, new ScanCommand(), state);

        Assert.False(result.IsAllowed);
        Assert.Equal("capability-not-defined", result.Code);
    }

    [Fact]
    public void Evaluate_ScriptActorWithoutCapability_RejectsMappedCommand()
    {
        var policy = CreatePolicy();
        var state = CreateState();

        var result = policy.Evaluate(
            Script,
            new StartActivityCommand(ActivityArea.Work, "pixelworks"),
            state);

        Assert.False(result.IsAllowed);
        Assert.Equal("capability-not-available", result.Code);
    }

    [Fact]
    public void Evaluate_ScriptActor_PreservesExistingScriptRestrictions()
    {
        var policy = CreatePolicy();
        var state = CreateState(new GameProgressionState(ProgressionMode.Freeplay));

        var result = policy.Evaluate(Script, new AddPlayerMoneyCommand(1), state);

        Assert.False(result.IsAllowed);
        Assert.Equal("script-command-forbidden", result.Code);
    }

    private static CapabilityActorPolicy CreatePolicy(bool includeScanCapability = true)
    {
        ProgressionCapability[] capabilities = includeScanCapability
            ? [
                new ProgressionCapability("network.scan", "Network scan", "Scan the network.", false, null),
                new ProgressionCapability("activities.work", "Work", "Work at a company.", false, null)
            ]
            : [];
        var progression = new GameplayProgressionCatalog(
            capabilities.ToImmutableArray(),
            [],
            [new ProgressionMilestone(
                "tutorial.scan-unlocked", "Scan unlocked", "The scan capability is granted.",
                "test.scan-unlocked", ImmutableArray<NullByte.Core.Conditions.FactPayloadFilter>.Empty,
                ["network.scan"])]);
        return new CapabilityActorPolicy(
            ScriptRestrictedActorPolicy.Instance,
            new CapabilityAvailability(new ProgramCatalog([], progression)));
    }

    private static GameState CreateState(GameProgressionState? progression = null)
    {
        var network = new Network();
        network.AddServer(new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true));
        return new GameState(new Player(0), network, DateTimeOffset.UnixEpoch,
            progression: progression ?? new GameProgressionState(ProgressionMode.Tutorial));
    }
}
