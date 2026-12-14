using NullByte.Content.Conditions;

namespace NullByte.Content.Narrative;

/// <summary>Root of authored SYSTEM dialogue content.</summary>
public sealed record DialogueContentDefinition
{
    public IReadOnlyList<DialogueEntryDefinition?>? Entries { get; init; } = [];
}

/// <summary>A player-initiated Topic or system-initiated Scene.</summary>
public sealed record DialogueEntryDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Act { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string RootNodeId { get; init; } = string.Empty;
    public string? PendingNotice { get; init; }
    public ConditionDefinition? Requirements { get; init; }
    public IReadOnlyList<DialogueNodeDefinition?>? Nodes { get; init; } = [];
}

/// <summary>One SYSTEM message and its optional player replies/additions.</summary>
public sealed record DialogueNodeDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<DialogueReplyDefinition?>? Replies { get; init; } = [];
    public IReadOnlyList<DialogueAdditionDefinition?>? Additions { get; init; } = [];
}

/// <summary>A player reply and optional transition to another node.</summary>
public sealed record DialogueReplyDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string? NextNodeId { get; init; }
}

/// <summary>Conditional SYSTEM text appended when a node is displayed.</summary>
public sealed record DialogueAdditionDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public ConditionDefinition? Condition { get; init; }
}
