using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Narrative;
using NullByte.Core.Persistence.Model;
using NullByte.Core.Persistence.Restoration;
using NullByte.Domain.Progression;
using NullByte.Infrastructure.Persistence.Serialization;

namespace NullByte.Infrastructure.Tests.Persistence;

public sealed class NarrativeDeliveryPersistenceTests
{
    [Fact]
    public void SaveRestore_AcknowledgementBoundary_RetriesBeforeAckAndSuppressesAfterPersistedAck()
    {
        var serializer = new GameSaveSerializer();
        var runId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var firstId = $"run:{runId:N}:event.first";
        var secondId = "permanent:event.second";
        var snapshot = CreateSnapshot(runId, firstId, secondId);
        var catalog = new NarrativeCatalog(
        [
            new NarrativeEvent("event.first", "act-1", "system", "fact.first", null, "First", NarrativeDeliveryScope.Run, [], null),
            new NarrativeEvent("event.second", "act-1", "system", "fact.second", null, "Second", NarrativeDeliveryScope.Permanent, [], null)
        ],
        [],
        []);
        var restorer = new GameSaveRestorer(
            [], new EmptyActivityCatalogProvider(),
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(catalog));

        // A crash before presentation acknowledgement leaves the original durable queue intact.
        var afterCrash = serializer.Deserialize(serializer.Serialize(snapshot));
        var firstRestore = restorer.Restore(afterCrash, "nullbyte.default", "1.0.0");
        var firstQueue = Assert.IsType<NarrativeDeliveryQueueSnapshot>(firstRestore.NarrativeDeliveries);
        Assert.Equal([firstId, secondId], firstQueue.Pending.Select(item => item.Id));

        // Acknowledgement is persisted only after the presentation host accepts the item.
        var queue = new NarrativeDeliveryQueue(runId, firstQueue);
        Assert.True(queue.Acknowledge(firstId));
        var acknowledged = queue.Capture();
        var afterAcknowledgement = snapshot with
        {
            PendingNarrativeDeliveries = acknowledged.Pending,
            AcknowledgedNarrativeDeliveryIds = acknowledged.AcknowledgedIds
        };

        var reloaded = serializer.Deserialize(serializer.Serialize(afterAcknowledgement));
        var secondRestore = restorer.Restore(reloaded, "nullbyte.default", "1.0.0");
        var secondQueue = Assert.IsType<NarrativeDeliveryQueueSnapshot>(secondRestore.NarrativeDeliveries);

        Assert.Equal(secondId, Assert.Single(secondQueue.Pending).Id);
        Assert.Contains(firstId, secondQueue.AcknowledgedIds);
    }

    private static GameSaveSnapshot CreateSnapshot(Guid runId, string firstId, string secondId)
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1000m,
            TimeSpan.Zero,
            TimeSpan.Zero,
            0,
            1,
            [new GameSaveServerSnapshot(homeId, "home", 0m, 100m, 1, 1, 8, true)],
            [],
            "nullbyte.default",
            "1.0.0")
        {
            HomeServerId = homeId,
            CurrentServerId = homeId,
            DiscoveredServerIds = [homeId],
            PlayerWorkingDirectory = "/",
            ProgressionMode = ProgressionMode.Tutorial.ToString(),
            ProgressionRunId = runId,
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery(firstId, "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Run, 1),
                new NarrativeDelivery(secondId, "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Permanent, 2)
            ]
        };
    }

    private sealed class EmptyActivityCatalogProvider : IActivityCatalogProvider
    {
        public ActivityCatalogDefinition Load() => new([], [], [], []);
    }

    private sealed class StubNarrativeCatalogProvider(NarrativeCatalog catalog) : INarrativeCatalogProvider
    {
        public NarrativeCatalog Load() => catalog;
    }
}
