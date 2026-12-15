using System.Collections.Immutable;

namespace NullByte.Core.Narrative;

/// <summary>
/// Owner-thread queue for durable narrative deliveries. IDs are deterministic within their
/// declared scope, so a replayed fact cannot enqueue an item already pending or acknowledged.
/// </summary>
public sealed class NarrativeDeliveryQueue
{
    private readonly Guid runId;
    private readonly List<NarrativeDelivery> pending;
    private readonly HashSet<string> pendingIds;
    private readonly HashSet<string> acknowledgedIds;
    private long nextSequence;

    public NarrativeDeliveryQueue(Guid runId, NarrativeDeliveryQueueSnapshot? snapshot = null)
    {
        if (runId == Guid.Empty)
            throw new ArgumentException("A narrative queue requires a non-empty progression run ID.", nameof(runId));

        this.runId = runId;
        snapshot ??= NarrativeDeliveryQueueSnapshot.Empty;
        if (snapshot.Pending.IsDefault || snapshot.AcknowledgedIds.IsDefault)
            throw new ArgumentException("The narrative delivery snapshot collections must be initialized.", nameof(snapshot));

        if (snapshot.Pending.Any(item => item is null))
            throw new ArgumentException("The narrative delivery snapshot contains a missing delivery.", nameof(snapshot));

        pending = [.. snapshot.Pending.OrderBy(item => item.Sequence)];
        pendingIds = new HashSet<string>(StringComparer.Ordinal);
        acknowledgedIds = new HashSet<string>(snapshot.AcknowledgedIds, StringComparer.Ordinal);
        var sequences = new HashSet<long>();

        foreach (var delivery in pending)
        {
            ValidateDelivery(delivery);
            if (!sequences.Add(delivery.Sequence))
                throw new ArgumentException("The narrative delivery snapshot contains duplicate sequence numbers.", nameof(snapshot));
            if (!pendingIds.Add(delivery.Id) || acknowledgedIds.Contains(delivery.Id))
                throw new ArgumentException("The narrative delivery snapshot contains duplicate or acknowledged pending IDs.", nameof(snapshot));
            if (delivery.Scope == NarrativeDeliveryScope.Run && !delivery.Id.StartsWith($"run:{runId:N}:", StringComparison.Ordinal))
                throw new ArgumentException("A run-scoped delivery belongs to a different progression run.", nameof(snapshot));
        }

        if (acknowledgedIds.Any(string.IsNullOrWhiteSpace) ||
            acknowledgedIds.Count != snapshot.AcknowledgedIds.Length ||
            acknowledgedIds.Any(id => id.StartsWith("run:", StringComparison.Ordinal) &&
                !id.StartsWith($"run:{runId:N}:", StringComparison.Ordinal)))
            throw new ArgumentException("The narrative acknowledgement collection contains invalid, duplicate or foreign-run IDs.", nameof(snapshot));

        nextSequence = pending.Count == 0 ? 1 : checked(pending.Max(item => item.Sequence) + 1);
    }

    public ImmutableArray<NarrativeDelivery> Pending => pending.OrderBy(item => item.Sequence).ToImmutableArray();

    public bool Enqueue(NarrativeEvent definition, string message)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(message);

        var id = definition.DeliveryScope == NarrativeDeliveryScope.Permanent
            ? $"permanent:{definition.Id}"
            : $"run:{runId:N}:{definition.Id}";

        if (pendingIds.Contains(id) || acknowledgedIds.Contains(id))
            return false;

        pending.Add(new NarrativeDelivery(id, definition.Id, definition.Act, definition.Category, message, definition.DeliveryScope, nextSequence++));
        pendingIds.Add(id);
        return true;
    }

    /// <summary>
    /// Records a discovered file once. Freeplay records the discovery without queuing a tutorial
    /// message; Tutorial queues the authored message for presentation.
    /// </summary>
    public bool RecordDiscovery(NarrativeDiscovery discovery, bool suppressDelivery)
    {
        ArgumentNullException.ThrowIfNull(discovery);

        var id = $"permanent:discovery:{discovery.Id}";
        if (pendingIds.Contains(id) || acknowledgedIds.Contains(id))
            return false;

        if (suppressDelivery)
            return acknowledgedIds.Add(id);

        pending.Add(new NarrativeDelivery(
            id,
            discovery.Id,
            "act-1",
            "discovery",
            discovery.Message,
            NarrativeDeliveryScope.Permanent,
            nextSequence++));
        pendingIds.Add(id);
        return true;
    }

    /// <summary>Acknowledges an item only after the presentation host accepts it.</summary>
    public bool Acknowledge(string deliveryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deliveryId);
        if (!pendingIds.Remove(deliveryId))
            return false;

        pending.RemoveAll(item => item.Id.Equals(deliveryId, StringComparison.Ordinal));
        acknowledgedIds.Add(deliveryId);
        return true;
    }

    public NarrativeDeliveryQueueSnapshot Capture() =>
        new(Pending, acknowledgedIds.Order(StringComparer.Ordinal).ToImmutableArray());

    private static void ValidateDelivery(NarrativeDelivery delivery)
    {
        if (delivery is null ||
            string.IsNullOrWhiteSpace(delivery.Id) ||
            string.IsNullOrWhiteSpace(delivery.ContentId) ||
            string.IsNullOrWhiteSpace(delivery.Act) ||
            string.IsNullOrWhiteSpace(delivery.Category) ||
            string.IsNullOrWhiteSpace(delivery.Message) ||
            !Enum.IsDefined(delivery.Scope) ||
            delivery.Sequence < 1)
            throw new ArgumentException("The narrative delivery snapshot contains an invalid delivery.");
    }
}
