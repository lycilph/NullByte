using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using NullByte.Core.Facts;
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
    public void Handle_Freeplay_ReturnsAllAuthoredGuideEntries()
    {
        var handler = CreateHandler();
        var state = CreateState(new GameProgressionState(ProgressionMode.Freeplay));

        var entries = handler.Handle(new GetJournalGuideQuery(), state);

        Assert.Equal(13, entries.Length);
    }

    private static GetJournalGuideQueryHandler CreateHandler()
    {
        var capabilities = new[]
        {
            new ProgressionCapability("player.inspect", "Inspect player", "Status.", true, null),
            new ProgressionCapability("host.controls", "Host controls", "Controls.", false, null),
            new ProgressionCapability("network.scan", "Network scan", "Scan.", false, null)
        };
        var milestones = new[]
        {
            new ProgressionMilestone(
                "tutorial.host-unlocked", "Host unlocked", "Host controls become available.",
                "test.host-unlocked", ImmutableArray<FactPayloadFilter>.Empty, ["host.controls"])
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
