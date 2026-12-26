using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

public sealed record SnapshotNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    Lifetime Lifetime,
    bool Seen);

public sealed record SnapshotDialogueScene(string EntryId, string NodeId, bool? Announced);

public sealed record SnapshotDialoguePath(string EntryId, ImmutableArray<string> ReplyIds);

public sealed record SnapshotChronicle(
    ImmutableArray<string> PermanentCompletedRules,
    ImmutableArray<string> RunCompletedRules,
    ImmutableArray<string> PermanentUnlocks,
    ImmutableArray<string> RunUnlocks,
    long NextEntryId,
    ImmutableArray<SnapshotNarrativeEntry> Entries,
    ImmutableArray<string> Discoveries,
    ImmutableArray<SnapshotDialogueScene> QueuedDialogueScenes,
    ImmutableArray<string> CompletedDialogueEntries,
    ImmutableArray<SnapshotDialoguePath> DialoguePaths);
