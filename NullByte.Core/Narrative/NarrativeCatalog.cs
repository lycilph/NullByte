using System.Collections.Immutable;
using NullByte.Core.Conditions;
using NullByte.Core.Facts;

namespace NullByte.Core.Narrative;

/// <summary>Immutable runtime representation of all authored narrative content.</summary>
public sealed record NarrativeCatalog(
    ImmutableArray<NarrativeEvent> Events,
    ImmutableArray<NarrativeDiscovery> Discoveries,
    ImmutableArray<DialogueEntry> DialogueEntries)
{
    /// <summary>Presentation assets authored separately from dialogue text.</summary>
    public ImmutableArray<NarrativeImage> Images { get; init; } = [];

    public static NarrativeCatalog Empty { get; } = new([], [], []);
}

public enum NarrativeDeliveryScope
{
    Run,
    Permanent
}

public enum DialogueEntryKind
{
    Topic,
    Scene
}

public sealed record NarrativeEvent(
    string Id,
    string Act,
    string Category,
    string FactId,
    string? MilestoneId,
    string Message,
    NarrativeDeliveryScope DeliveryScope,
    ImmutableArray<FactPayloadFilter> Filters,
    GameCondition? Requirements);

public sealed record NarrativeDiscovery(
    string Id,
    string Hostname,
    string Path,
    bool IsRequired,
    string Message,
    string FileContent);

public sealed record NarrativeImage(string Id, string Source, string AltText);

public sealed record DialogueEntry(
    string Id,
    DialogueEntryKind Kind,
    string Act,
    string Category,
    string Title,
    string RootNodeId,
    string? PendingNotice,
    GameCondition? Requirements,
    ImmutableArray<DialogueNode> Nodes);

public sealed record DialogueNode(
    string Id,
    string Text,
    ImmutableArray<DialogueReply> Replies,
    ImmutableArray<DialogueAddition> Additions);

public sealed record DialogueReply(string Id, string Text, string? NextNodeId);

public sealed record DialogueAddition(string Id, string Text, GameCondition Condition);
