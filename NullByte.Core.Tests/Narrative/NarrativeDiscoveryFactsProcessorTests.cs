using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.Narrative;

public sealed class NarrativeDiscoveryFactsProcessorTests
{
    private static readonly Guid ServerId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public void Process_MatchingFileReadFact_QueuesPermanentDiscoveryDelivery()
    {
        var discovery = CreateDiscovery();
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(discovery, queue).Process(
            CreateState(),
            [new FileReadFact(ServerId, "n00dles", discovery.Path, "profile.cfg")],
            CreateContext());

        var delivery = Assert.Single(queue.Pending);
        Assert.Equal("permanent:discovery:archive.profile", delivery.Id);
        Assert.Equal(discovery.Id, delivery.ContentId);
        Assert.Equal(discovery.Message, delivery.Message);
        Assert.Equal(NarrativeDeliveryScope.Permanent, delivery.Scope);
    }

    [Fact]
    public void Process_RepeatedFileReadFact_QueuesDiscoveryOnlyOnce()
    {
        var discovery = CreateDiscovery();
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var processor = CreateProcessor(discovery, queue);
        var fact = new FileReadFact(ServerId, "n00dles", discovery.Path, "profile.cfg");

        processor.Process(CreateState(), [fact], CreateContext());
        processor.Process(CreateState(), [fact], CreateContext());

        Assert.Single(queue.Pending);
    }

    [Fact]
    public void Process_FreeplayRead_RecordsDiscoveryWithoutQueuingTutorialMessage()
    {
        var discovery = CreateDiscovery();
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(discovery, queue).Process(
            CreateState(ProgressionMode.Freeplay),
            [new FileReadFact(ServerId, "n00dles", discovery.Path, "profile.cfg")],
            CreateContext());

        Assert.Empty(queue.Pending);
        Assert.Contains("permanent:discovery:archive.profile", queue.Capture().AcknowledgedIds);
    }

    [Fact]
    public void Process_DiscoveryAcknowledgedBeforeSave_RestoredQueueSuppressesReplay()
    {
        var discovery = CreateDiscovery();
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());
        var processor = CreateProcessor(discovery, queue);
        var fact = new FileReadFact(ServerId, "n00dles", discovery.Path, "profile.cfg");

        processor.Process(CreateState(), [fact], CreateContext());
        var delivery = Assert.Single(queue.Pending);
        Assert.True(queue.Acknowledge(delivery.Id));

        var restoredQueue = new NarrativeDeliveryQueue(Guid.NewGuid(), queue.Capture());
        CreateProcessor(discovery, restoredQueue).Process(CreateState(), [fact], CreateContext());

        Assert.Empty(restoredQueue.Pending);
        Assert.Contains(delivery.Id, restoredQueue.Capture().AcknowledgedIds);
    }

    [Fact]
    public void Process_UnregisteredFileRead_DoesNotQueueDelivery()
    {
        var queue = new NarrativeDeliveryQueue(Guid.NewGuid());

        CreateProcessor(CreateDiscovery(), queue).Process(
            CreateState(),
            [new FileReadFact(ServerId, "n00dles", "etc/other.cfg", "other.cfg")],
            CreateContext());

        Assert.Empty(queue.Pending);
    }

    private static NarrativeDiscoveryFactsProcessor CreateProcessor(
        NarrativeDiscovery discovery,
        NarrativeDeliveryQueue queue) =>
        new(new NarrativeCatalog([], [discovery], []), queue);

    private static NarrativeDiscovery CreateDiscovery() =>
        new(
            "archive.profile",
            "n00dles",
            "etc/system/profile.cfg",
            false,
            "A profile was recovered.",
            "profile content");

    private static GameState CreateState(ProgressionMode mode = ProgressionMode.Tutorial) =>
        new(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch,
            progression: new GameProgressionState(mode));

    private static GameTickContext CreateContext() => new(factory => factory(0));
}
