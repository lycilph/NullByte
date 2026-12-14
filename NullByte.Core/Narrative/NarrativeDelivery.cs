using System.Collections.Immutable;

namespace NullByte.Core.Narrative;

/// <summary>A durable narrative item awaiting presentation acknowledgement.</summary>
public sealed record NarrativeDelivery(
    string Id,
    string ContentId,
    string Act,
    string Category,
    string Message,
    NarrativeDeliveryScope Scope,
    long Sequence);

/// <summary>Persisted delivery state. Acknowledged IDs are retained to suppress replay.</summary>
public sealed record NarrativeDeliveryQueueSnapshot(
    ImmutableArray<NarrativeDelivery> Pending,
    ImmutableArray<string> AcknowledgedIds)
{
    public static NarrativeDeliveryQueueSnapshot Empty { get; } = new([], []);
}
