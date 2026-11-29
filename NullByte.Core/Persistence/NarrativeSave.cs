using NullByte.Core.Domain;

namespace NullByte.Core.Persistence;

public sealed record NarrativeSave
{
    public required NarrativeProgressionMode Mode { get; init; }
    public required IReadOnlyList<string> UnlockedCapabilities { get; init; }
    public required IReadOnlyList<string> CompletedMilestones { get; init; }
    public required IReadOnlyList<string> DeliveredMessages { get; init; }
    public required IReadOnlyList<string> DiscoveredDiscoveries { get; init; }
    /// <summary>Finished SYSTEM conversations and the replies chosen in them. Added in version 10.</summary>
    public required DialogueSave Dialogue { get; init; }
}

public sealed record DialogueSave
{
    /// <summary>IDs of the dialogue entries (topics and scenes) that have been finished.</summary>
    public required IReadOnlyList<string> Completed { get; init; }

    /// <summary>The reply chosen at each node of a finished conversation, by node ID.</summary>
    public required IReadOnlyDictionary<string, string> Choices { get; init; }
}
