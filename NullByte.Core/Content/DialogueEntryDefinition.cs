using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record DialogueEntryDefinition(
    string Id,
    string Title,
    string RootNodeId,
    ImmutableArray<DialogueNodeDefinition> Nodes);
