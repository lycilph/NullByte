using System.Diagnostics;
namespace NullByte.Core.Domain;

/// <summary>
/// Durable narrative progression state. Capability IDs and milestone IDs are stable content identifiers.
/// </summary>
[DebuggerDisplay("Mode: {Mode}, Milestones: {CompletedMilestones.Count}, Discoveries: {DiscoveredDiscoveries.Count}")]
public sealed class NarrativeState
{
    public NarrativeState(
        NarrativeProgressionMode mode,
        IEnumerable<string>? unlockedCapabilities = null,
        IEnumerable<string>? completedMilestones = null,
        IEnumerable<string>? deliveredMessages = null)
    {
        Mode = mode;
        UnlockedCapabilities = new HashSet<string>(unlockedCapabilities ?? [], StringComparer.Ordinal);
        CompletedMilestones = new HashSet<string>(completedMilestones ?? [], StringComparer.Ordinal);
        DeliveredMessages = new HashSet<string>(deliveredMessages ?? [], StringComparer.Ordinal);
    }

    public NarrativeProgressionMode Mode { get; set; }

    public HashSet<string> UnlockedCapabilities { get; }

    public HashSet<string> CompletedMilestones { get; }

    public HashSet<string> DeliveredMessages { get; }

    /// <summary>Stable IDs of narrative discoveries the player has read.</summary>
    public HashSet<string> DiscoveredDiscoveries { get; } = new(StringComparer.Ordinal);

    /// <summary>Stable IDs of dialogue entries (topics and scenes) the player has finished.</summary>
    public HashSet<string> CompletedDialogues { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The reply the player chose at each node of a finished conversation, by node ID.
    /// Choices are committed when a conversation finishes, never while it is under way.
    /// </summary>
    public Dictionary<string, string> DialogueChoices { get; } = new(StringComparer.Ordinal);

    public bool IsFreeplay => Mode == NarrativeProgressionMode.Freeplay;

    public bool HasCapability(string capability)
        => IsFreeplay || UnlockedCapabilities.Contains(capability);

    public void EnsureCapability(string capability)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(capability);
        if (!HasCapability(capability))
            throw new InvalidOperationException($"Capability '{capability}' is not available.");
    }

    public bool CompleteMilestone(string milestone)
        => CompletedMilestones.Add(milestone);

    public bool DeliverMessage(string message)
        => DeliveredMessages.Add(message);

    public bool DiscoverDiscovery(string discoveryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(discoveryId);
        return DiscoveredDiscoveries.Add(discoveryId);
    }

    public void UnlockCapability(string capability)
        => UnlockedCapabilities.Add(capability);

    public bool CompleteDialogue(string entryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entryId);
        return CompletedDialogues.Add(entryId);
    }

    public void RecordDialogueChoice(string nodeId, string replyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(replyId);
        DialogueChoices[nodeId] = replyId;
    }

    public bool HasChosen(string nodeId, string replyId)
        => DialogueChoices.TryGetValue(nodeId, out var chosen) && string.Equals(chosen, replyId, StringComparison.Ordinal);
}
