using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal sealed record PermanentProgression(
    ImmutableArray<string> CompletedRules,
    ImmutableArray<string> Unlocks,
    long NextEntryId,
    ImmutableArray<PermanentNarrativeEntry> Entries,
    ImmutableArray<string> Discoveries,
    ImmutableArray<string> CompletedDialogueEntries,
    ImmutableArray<DialogueChoiceState> DialogueChoices);

internal sealed record PermanentNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    bool Seen);
