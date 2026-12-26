using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class ChronicleHandlers
{
    public static CommandResult<bool> Handle(
        MarkNarrativeSeenCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        var entry = context.Chronicle.FindEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "narrative-entry-not-found",
                $"Narrative entry {command.EntryId} does not exist.");
        }

        entry.Seen = true;
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<bool> Handle(
        CompleteDialogueEntryCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.EntryId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                "A dialogue entry ID is required.");
        }

        var entry = context.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        if (entry.Kind == DialogueEntryKind.Scene)
        {
            if (context.Chronicle.IsDialogueEntryCompleted(entry.Id))
            {
                return CommandResult<bool>.Rejected(
                    "dialogue-scene-completed",
                    $"Dialogue scene '{entry.Id}' has already been completed.");
            }
            if (!context.Chronicle.IsDialogueScenePending(entry.Id))
            {
                return CommandResult<bool>.Rejected(
                    "dialogue-scene-not-pending",
                    $"Dialogue scene '{entry.Id}' is not pending.");
            }
        }

        if (!DialogueRuntime.IsEntryAvailable(
                entry,
                context.Chronicle,
                context.Programs,
                context.Mode))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-available",
                $"Dialogue entry '{entry.Id}' is not available.");
        }

        var selected = command.SelectedReplyIds.IsDefault
            ? ImmutableArray<string>.Empty
            : command.SelectedReplyIds;
        if (!ChronicleState.TryResolve(entry, selected, out var resolution))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-invalid-path",
                "The selected dialogue path is not valid.");
        }
        if (!resolution.IsComplete)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-invalid-path",
                "The selected dialogue path is not complete.");
        }

        context.Chronicle.CompleteDialogueEntry(entry.Id, resolution.SelectedReplyIds);
        context.Emit(new DialogueEntryCompleted(entry.Id));
        return CommandResult<bool>.Success(true);
    }

    public static DialogueEntriesQueryResult Handle(GetDialogueEntriesQuery query, IGameQueryContext context) =>
        new(DialogueRuntime.GetEntries(
            context.Content,
            context.Chronicle,
            context.Programs,
            context.Mode));

    public static DialogueConversationQueryResult? Handle(
        GetDialogueConversationQuery query,
        IGameQueryContext context) =>
        DialogueRuntime.GetConversation(
            context.Content,
            context.Chronicle,
            context.Programs,
            context.Mode,
            query.EntryId,
            query.SelectedReplyIds.IsDefault ? [] : query.SelectedReplyIds);

    public static JournalGuideQueryResult Handle(GetJournalGuideQuery query, IGameQueryContext context)
    {
        var entries = context.Content.JournalGuideEntries
            .Where(entry =>
                context.Mode == ProgressionMode.Freeplay ||
                entry.RequiredUnlockIds.IsDefaultOrEmpty ||
                entry.RequiredUnlockIds.All(context.Chronicle.IsUnlocked))
            .Select(entry => new JournalGuideEntryQueryResult(entry.Id, entry.Title, entry.Content))
            .ToImmutableArray();
        return new JournalGuideQueryResult(entries);
    }
}
