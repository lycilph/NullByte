using NullByte.Core.Content;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

public sealed record JournalGuideQueryResult(ImmutableArray<JournalGuideEntryQueryResult> Entries);

public sealed record JournalGuideEntryQueryResult(string Id, string Title, string Content);

public sealed record DialogueEntrySummaryQueryResult(
    string Id,
    DialogueEntryKind Kind,
    string Act,
    string Category,
    string Title,
    bool IsPending,
    bool IsCompleted);

public sealed record DialogueEntriesQueryResult(ImmutableArray<DialogueEntrySummaryQueryResult> Entries);

public sealed record DialogueReplyOptionQueryResult(string Id, string Text, string? NextNodeId);

public sealed record DialogueConversationQueryResult(
    string EntryId,
    string NodeId,
    string Text,
    ImmutableArray<DialogueReplyOptionQueryResult> Replies,
    ImmutableArray<string> Additions,
    bool IsComplete);
