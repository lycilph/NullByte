namespace NullByte.Core.Content;

public sealed record DialogueReplyDefinition(string Id, string Text, string? NextNodeId = null);

public sealed record DialogueAdditionDefinition(string Id, string Text, NarrativeCondition Condition);
