using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Core.Narrative;

/// <summary>Immutable entry metadata presented by the SYSTEM channel.</summary>
public sealed record DialogueEntrySummary(
    string Id,
    DialogueEntryKind Kind,
    string Act,
    string Category,
    string Title,
    bool IsPending,
    bool IsCompleted);

/// <summary>A player response available at the current dialogue node.</summary>
public sealed record DialogueReplyOption(string Id, string Text, string? NextNodeId);

/// <summary>Immutable presentation data for a node after applying a tentative reply path.</summary>
public sealed record DialogueConversationView(
    string EntryId,
    string NodeId,
    string Text,
    ImmutableArray<DialogueReplyOption> Replies,
    ImmutableArray<string> Additions,
    bool IsComplete = false);

/// <summary>Lists authored Topics and currently pending Scenes with their durable progress.</summary>
public sealed record GetDialogueEntriesQuery : IGameQuery<ImmutableArray<DialogueEntrySummary>>;

/// <summary>
/// Resolves the node reached by a tentative sequence of replies. The sequence is not
/// committed; it is supplied again when the conversation is completed.
/// </summary>
public sealed record GetDialogueConversationQuery(
    string EntryId,
    ImmutableArray<string> SelectedReplyIds) : IGameQuery<DialogueConversationView?>;

/// <summary>Atomically records a fully validated, completed dialogue reply path.</summary>
public sealed record CompleteDialogueEntryCommand(
    string EntryId,
    DialogueEntryKind Kind,
    ImmutableArray<string> SelectedReplyIds) : ICommand<bool>;
