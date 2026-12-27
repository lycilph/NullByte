using System.Collections.Immutable;

namespace NullByte.Core.Content;

public enum DialogueEntryKind
{
    Topic,
    Scene
}

public sealed record DialogueEntryDefinition(
    string Id,
    string Title,
    string RootNodeId,
    ImmutableArray<DialogueNodeDefinition> Nodes,
    DialogueEntryKind Kind = DialogueEntryKind.Topic,
    string Act = "",
    string Category = "",
    NarrativeCondition? Requirements = null,
    string? PendingNotice = null);
