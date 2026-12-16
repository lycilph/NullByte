using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using NullByte.Core.Conditions;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GetJournalGuideQueryTests
{
    [Fact]
    public void Handle_TutorialMode_ReturnsOnlyEntriesForAvailableCapabilities()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(
            ProgressionMode.Tutorial,
            completedMilestoneIds: ["tutorial.host-unlocked"]));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Contains(entries, entry => entry.Id == "journal.status");
        Assert.Contains(entries, entry => entry.Id == "journal.host");
        Assert.DoesNotContain(entries, entry => entry.Id == "journal.scan");
    }

    [Fact]
    public void Handle_ScriptExecutionUnlocked_DoesNotAdvertiseProcessInspectionOrControl()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(
            ProgressionMode.Tutorial,
            completedMilestoneIds: ["tutorial.scripts-execute-unlocked"]));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Contains(entries, entry => entry.Id == "journal.scripts");
        Assert.DoesNotContain(entries, entry => entry.Id == "journal.processes");
        Assert.DoesNotContain(entries, entry => entry.Id == "journal.process-control");
    }

    [Fact]
    public void Handle_ProcessCapabilitiesUnlocked_IncludesInspectionAndControlEntries()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(
            ProgressionMode.Tutorial,
            completedMilestoneIds:
            [
                "tutorial.scripts-execute-unlocked",
                "tutorial.scripts-inspect-unlocked",
                "tutorial.scripts-control-unlocked"
            ]));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Contains(entries, entry => entry.Id == "journal.processes");
        Assert.Contains(entries, entry => entry.Id == "journal.process-control");
    }

    [Fact]
    public void Handle_TutorialMode_AssignsGrantingMilestoneNameAndPathOrder()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(
            ProgressionMode.Tutorial,
            completedMilestoneIds: ["tutorial.host-unlocked"]));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        var status = Assert.Single(entries, entry => entry.Id == "journal.status");
        Assert.Null(status.UnlockedByMilestoneName);
        Assert.Equal(0, status.PathOrder);

        var host = Assert.Single(entries, entry => entry.Id == "journal.host");
        Assert.Equal("Host unlocked", host.UnlockedByMilestoneName);
        Assert.True(host.PathOrder > status.PathOrder);
    }

    [Fact]
    public void Handle_Freeplay_OrdersEntriesByGrantingMilestoneThenAuthoredOrder()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(ProgressionMode.Freeplay));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Equal(Enumerable.Range(0, entries.Length).ToArray(), entries.Select(entry => entry.PathOrder).ToArray());
        Assert.Equal("journal.status", entries[0].Id);
        Assert.True(entries.ToList().FindIndex(entry => entry.Id == "journal.host")
            < entries.ToList().FindIndex(entry => entry.Id == "journal.scripts"));
        Assert.True(entries.ToList().FindIndex(entry => entry.Id == "journal.scripts")
            < entries.ToList().FindIndex(entry => entry.Id == "journal.processes"));
        Assert.Equal(
            "Scripts execute unlocked",
            entries.Single(entry => entry.Id == "journal.scripts").UnlockedByMilestoneName);
    }

    [Fact]
    public void Handle_Freeplay_ReturnsAllAuthoredGuideEntries()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(ProgressionMode.Freeplay));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Equal(15, entries.Length);
    }

    private static GetJournalGuideQueryHandler CreateHandler()
    {
        var capabilities = new[]
        {
            ("player.inspect", true), ("host.controls", false), ("network.scan", false),
            ("network.analyze", false), ("network.connect", false), ("server.root-access", false),
            ("server.operations", false), ("files.navigation", false), ("scripts.execute", false),
            ("scripts.inspect", false), ("scripts.control", false), ("botnet.inspect", false),
            ("cloud.inspect", false), ("factions.inspect", false), ("system.dialog", false)
        }.Select(item => new ProgressionCapability(item.Item1, item.Item1, item.Item1, item.Item2, null));
        var milestones = new[]
        {
            new ProgressionMilestone(
                "tutorial.host-unlocked", "Host unlocked", "Host controls become available.",
                "test.host-unlocked", ImmutableArray<FactPayloadFilter>.Empty, ["host.controls"]),
            new ProgressionMilestone(
                "tutorial.scripts-execute-unlocked", "Scripts execute unlocked", "Scripts can be started.",
                "test.scripts-execute-unlocked", ImmutableArray<FactPayloadFilter>.Empty, ["scripts.execute"]),
            new ProgressionMilestone(
                "tutorial.scripts-inspect-unlocked", "Scripts inspect unlocked", "Processes can be inspected.",
                "test.scripts-inspect-unlocked", ImmutableArray<FactPayloadFilter>.Empty, ["scripts.inspect"]),
            new ProgressionMilestone(
                "tutorial.scripts-control-unlocked", "Scripts control unlocked", "Processes can be stopped.",
                "test.scripts-control-unlocked", ImmutableArray<FactPayloadFilter>.Empty, ["scripts.control"])
        };
        var catalog = new GameplayProgressionCatalog(capabilities.ToImmutableArray(), [], milestones.ToImmutableArray());
        return new GetJournalGuideQueryHandler(new CapabilityAvailability(new ProgramCatalog([], catalog)));
    }

    private static GameState CreateState(GameProgressionState progression)
    {
        var network = new Network();
        network.AddServer(new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true));
        return new GameState(new Player(0), network, DateTimeOffset.UnixEpoch, progression: progression);
    }
}
