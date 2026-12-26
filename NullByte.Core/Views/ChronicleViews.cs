using NullByte.Core.Gameplay;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record UnlocksView(
    ImmutableArray<string> Unlocked,
    ImmutableArray<UnlockView> Unlocks = default);

public sealed record UnlockView(string Id, string Name, string Description, bool IsUnlocked);

public sealed record NarrativeView(
    ImmutableArray<NarrativeEntryView> Entries,
    ImmutableArray<DialogueSceneView> QueuedDialogueScenes = default,
    ImmutableArray<string> CompletedDialogueEntries = default,
    ImmutableArray<string> Discoveries = default);

public sealed record DialogueSceneView(
    string EntryId,
    string Title,
    string NodeId,
    string Text,
    ImmutableArray<DialogueReplyView> Replies,
    bool CanComplete);

public sealed record DialogueReplyView(string Id, string Text);

public sealed record NarrativeEntryView(
    long EntryId,
    string DefinitionId,
    string Text,
    Lifetime Lifetime,
    bool Seen);

public sealed record JournalGuideView(ImmutableArray<JournalGuideEntryView> Entries);

public sealed record JournalGuideEntryView(string Id, string Title, string Content);
