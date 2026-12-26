using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record DialogueNodeDefinition(
    string Id,
    string Text,
    ImmutableArray<DialogueReplyDefinition> Replies,
    ImmutableArray<DialogueAdditionDefinition> Additions = default);
