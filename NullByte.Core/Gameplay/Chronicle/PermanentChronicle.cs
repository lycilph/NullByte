using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

internal sealed record PermanentChronicle(
    ImmutableArray<string> CompletedRules,
    ImmutableArray<string> Unlocks,
    long NextEntryId,
    ImmutableArray<PermanentNarrativeEntry> Entries,
    ImmutableArray<string> Discoveries,
    ImmutableArray<string> CompletedDialogueEntries,
    ImmutableArray<DialoguePathState> DialoguePaths);

internal sealed record PermanentNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    bool Seen);

internal sealed record DialoguePathState(string EntryId, ImmutableArray<string> ReplyIds);
