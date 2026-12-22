using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

public sealed record SnapshotNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    ProgressionScope Scope,
    bool Seen);

public sealed record SnapshotProgression(
    ImmutableArray<string> PermanentCompletedRules,
    ImmutableArray<string> RunCompletedRules,
    ImmutableArray<string> PermanentUnlocks,
    ImmutableArray<string> RunUnlocks,
    long NextEntryId,
    ImmutableArray<SnapshotNarrativeEntry> Entries);
