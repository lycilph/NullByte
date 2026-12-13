using System.Collections.Immutable;
using System.Text.Json;

namespace NullByte.Core.Narrative;

/// <summary>Immutable runtime representation of all authored narrative content.</summary>
public sealed record NarrativeCatalog(
    ImmutableArray<NarrativeEvent> Events,
    ImmutableArray<NarrativeDiscovery> Discoveries,
    ImmutableArray<DialogueEntry> DialogueEntries)
{
    public static NarrativeCatalog Empty { get; } = new([], [], []);
}

public enum NarrativeDeliveryScope
{
    Run,
    Permanent
}

public enum FactPayloadFilterOperator
{
    Equals,
    NotEquals,
    GreaterThan,
    LessThan,
    Contains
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

public sealed record FactPayloadFilter(
    string Field,
    FactPayloadFilterOperator Operator,
    JsonElement Value);

public sealed record NarrativeDiscovery(
    string Id,
    string Hostname,
    string Path,
    bool IsRequired,
    string Message,
    string FileContent);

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

public abstract record GameCondition;

public sealed record AllOfGameCondition(ImmutableArray<GameCondition> Conditions) : GameCondition;

public sealed record AnyOfGameCondition(ImmutableArray<GameCondition> Conditions) : GameCondition;

public sealed record NotGameCondition(GameCondition Condition) : GameCondition;

public sealed record CapabilityAvailableGameCondition(string CapabilityId) : GameCondition;

public sealed record MilestoneCompletedGameCondition(string MilestoneId) : GameCondition;

public sealed record ProgramOwnedGameCondition(string ProgramId) : GameCondition;

public sealed record DiscoveryReadGameCondition(string DiscoveryId) : GameCondition;

public sealed record DialogueEntryCompletedGameCondition(string EntryId) : GameCondition;

public sealed record DialogueChoiceRecordedGameCondition(string EntryId, string ReplyId) : GameCondition;
