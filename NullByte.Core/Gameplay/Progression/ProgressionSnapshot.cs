using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

public sealed record SnapshotNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    ProgressionScope Scope,
    bool Seen);

public sealed record SnapshotDialogueScene(string EntryId, string NodeId);

public sealed record SnapshotDialogueChoice(string EntryId, string NodeId, string ReplyId);

public sealed record SnapshotProgression(
    ImmutableArray<string> PermanentCompletedRules,
    ImmutableArray<string> RunCompletedRules,
    ImmutableArray<string> PermanentUnlocks,
    ImmutableArray<string> RunUnlocks,
    long NextEntryId,
    ImmutableArray<SnapshotNarrativeEntry> Entries,
    ImmutableArray<string> Discoveries,
    ImmutableArray<SnapshotDialogueScene> QueuedDialogueScenes,
    ImmutableArray<string> CompletedDialogueEntries,
    ImmutableArray<SnapshotDialogueChoice> DialogueChoices);
