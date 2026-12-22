using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record JournalGuideEntryDefinition(
    string Id,
    string Title,
    string Content,
    ImmutableArray<string> RequiredUnlockIds);
