using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

public sealed record JournalGuideQueryResult(ImmutableArray<JournalGuideEntryQueryResult> Entries);

public sealed record JournalGuideEntryQueryResult(string Id, string Title, string Content);
