using NullByte.Core.Narrative;
using NullByte.Core.Conditions;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Narrative;

public sealed class NarrativeDeliveryQueueTests
{
    [Fact]
    public void Enqueue_DuplicateEvent_IsSuppressedWhilePendingAndAfterAcknowledgement()
    {
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var definition = CreateEvent();

        Assert.True(queue.Enqueue(definition, "message"));
        Assert.False(queue.Enqueue(definition, "message"));
        var delivery = Assert.Single(queue.Pending);

        Assert.True(queue.Acknowledge(delivery.Id));
        Assert.False(queue.Acknowledge(delivery.Id));
        Assert.False(queue.Enqueue(definition, "message"));
        Assert.Empty(queue.Pending);
    }

    [Fact]
    public void Enqueue_RunScopedEvent_UsesRunQualifiedStableId()
    {
        var runId = Guid.NewGuid();
        var queue = new NarrativeDeliveryQueue(runId);

        Assert.True(queue.Enqueue(CreateEvent(), "message"));

        Assert.Equal($"run:{runId:N}:event.hack", Assert.Single(queue.Pending).Id);
    }

    [Fact]
    public void Enqueue_PermanentEvent_UsesPermanentStableId()
    {
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        Assert.True(queue.Enqueue(CreateEvent(NarrativeDeliveryScope.Permanent), "message"));

        Assert.Equal("permanent:event.hack", Assert.Single(queue.Pending).Id);
    }

    [Fact]
    public void Capture_Restore_PreservesPendingAndAcknowledgedIds()
    {
        var runId = Guid.NewGuid();
        var queue = new NarrativeDeliveryQueue(runId);
        queue.Enqueue(CreateEvent(), "pending");
        var acknowledged = CreateEvent(id: "event.acknowledged");
        queue.Enqueue(acknowledged, "already shown");
        queue.Acknowledge(Assert.Single(queue.Pending.Where(item => item.ContentId == acknowledged.Id)).Id);

        var restored = new NarrativeDeliveryQueue(runId, queue.Capture());

        Assert.Equal("pending", Assert.Single(restored.Pending).Message);
        Assert.False(restored.Enqueue(acknowledged, "replayed"));
    }

    [Fact]
    public void Constructor_RunScopedDeliveryFromDifferentRun_Throws()
    {
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        queue.Enqueue(CreateEvent(), "message");

        Assert.Throws<ArgumentException>(() =>
            new NarrativeDeliveryQueue(Guid.NewGuid(), queue.Capture()));
    }

    [Fact]
    public void Constructor_DuplicatePendingSequenceNumbers_Throws()
    {
        var runId = Guid.NewGuid();
        var snapshot = new NarrativeDeliveryQueueSnapshot(
        [
            new NarrativeDelivery($"run:{runId:N}:event.first", "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Run, 1),
            new NarrativeDelivery($"run:{runId:N}:event.second", "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Run, 1)
        ],
        []);

        Assert.Throws<ArgumentException>(() => new NarrativeDeliveryQueue(runId, snapshot));
    }

    [Fact]
    public void Constructor_OutOfOrderPendingDeliveries_RestoresInSequenceOrder()
    {
        var runId = Guid.NewGuid();
        var snapshot = new NarrativeDeliveryQueueSnapshot(
        [
            new NarrativeDelivery($"run:{runId:N}:event.second", "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Run, 2),
            new NarrativeDelivery($"run:{runId:N}:event.first", "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Run, 1)
        ],
        []);

        var queue = new NarrativeDeliveryQueue(runId, snapshot);

        Assert.Equal(["First", "Second"], queue.Pending.Select(item => item.Message));
    }

    [Fact]
    public void Constructor_AcknowledgedRunDeliveryFromDifferentRun_Throws()
    {
        var runId = Guid.NewGuid();
        var otherRunId = Guid.NewGuid();
        var snapshot = new NarrativeDeliveryQueueSnapshot(
            [],
            [$"run:{otherRunId:N}:event.acknowledged"]);

        Assert.Throws<ArgumentException>(() => new NarrativeDeliveryQueue(runId, snapshot));
    }

    private static NarrativeEvent CreateEvent(
        NarrativeDeliveryScope scope = NarrativeDeliveryScope.Run,
        string id = "event.hack") =>
        new(id, "act1", "gameplay", "hack.completed", null, "message", scope, [], null);
}
