using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

public sealed record MarkNarrativeSeenCommand(long EntryId) : ICommand<bool>;

public sealed record CompleteDialogueEntryCommand(
    string EntryId,
    ImmutableArray<string> SelectedReplyIds = default) : ICommand<bool>;

public sealed record GetDialogueEntriesQuery : IQuery<DialogueEntriesQueryResult>;

public sealed record GetDialogueConversationQuery(
    string EntryId,
    ImmutableArray<string> SelectedReplyIds = default) : IQuery<DialogueConversationQueryResult?>;

public sealed record GetJournalGuideQuery : IQuery<JournalGuideQueryResult>;

public sealed record NarrativeEntryAdded(
    long EntryId,
    string DefinitionId,
    string Text,
    Lifetime Lifetime) : GameEvent;

public sealed record UnlockGranted(string UnlockId, Lifetime Lifetime) : GameEvent;

public sealed record DiscoveryRecorded(string DiscoveryId) : GameEvent;

public sealed record DialogueSceneQueued(string EntryId, string? PendingNotice = null) : GameEvent;

public sealed record DialogueEntryCompleted(string EntryId) : GameEvent;
