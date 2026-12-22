using NullByte.Core.Contracts;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

public sealed record MarkNarrativeSeenCommand(long EntryId) : ICommand<bool>;

public sealed record ChooseDialogueReplyCommand(string EntryId, string ReplyId) : ICommand<bool>;

public sealed record CompleteDialogueEntryCommand(string EntryId) : ICommand<bool>;

public sealed record GetJournalGuideQuery : IQuery<JournalGuideView>;

public sealed record JournalGuideView(ImmutableArray<JournalGuideEntryView> Entries);

public sealed record JournalGuideEntryView(string Id, string Title, string Content);

public sealed record NarrativeEntryAdded(
    long EntryId,
    string DefinitionId,
    string Text,
    Lifetime Lifetime) : GameEvent;

public sealed record UnlockGranted(string UnlockId, Lifetime Lifetime) : GameEvent;

public sealed record DiscoveryRecorded(string DiscoveryId) : GameEvent;

public sealed record DialogueSceneQueued(string EntryId) : GameEvent;

public sealed record DialogueReplyChosen(
    string EntryId,
    string NodeId,
    string ReplyId,
    string NextNodeId) : GameEvent;

public sealed record DialogueEntryCompleted(string EntryId) : GameEvent;
