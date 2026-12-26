using NullByte.Core.Contracts;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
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
        ChooseDialogueReplyCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.EntryId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                "A dialogue entry ID is required.");
        }
        if (string.IsNullOrWhiteSpace(command.ReplyId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-reply-not-found",
                "A dialogue reply ID is required.");
        }

        var entry = context.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        var scene = context.Chronicle.FindQueuedDialogueScene(entry.Id);
        if (scene is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        var node = ChronicleState.FindNode(entry, scene.NodeId);
        if (node is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-node-not-found",
                $"Dialogue node '{scene.NodeId}' does not exist in '{entry.Id}'.");
        }

        var reply = ChronicleState.FindReply(node, command.ReplyId);
        if (reply is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-reply-not-found",
                $"Dialogue reply '{command.ReplyId}' is not available at node '{node.Id}'.");
        }

        context.Chronicle.RecordDialogueChoice(entry.Id, node.Id, reply.Id);
        context.Chronicle.AdvanceDialogueScene(scene, reply.NextNodeId);
        context.Emit(new DialogueReplyChosen(entry.Id, node.Id, reply.Id, reply.NextNodeId));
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

        var scene = context.Chronicle.FindQueuedDialogueScene(entry.Id);
        if (scene is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        var node = ChronicleState.FindNode(entry, scene.NodeId);
        if (node is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-node-not-found",
                $"Dialogue node '{scene.NodeId}' does not exist in '{entry.Id}'.");
        }
        if (!node.Replies.IsEmpty)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-complete",
                $"Dialogue entry '{entry.Id}' still has replies to choose.");
        }

        if (!context.Chronicle.CompleteDialogueEntry(entry.Id))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        context.Emit(new DialogueEntryCompleted(entry.Id));
        return CommandResult<bool>.Success(true);
    }

    public static JournalGuideQueryResult Handle(GetJournalGuideQuery query, IGameQueryContext context)
    {
        var entries = context.Content.JournalGuideEntries
            .Where(entry =>
                entry.RequiredUnlockIds.IsDefaultOrEmpty ||
                entry.RequiredUnlockIds.All(context.Chronicle.IsUnlocked))
            .Select(entry => new JournalGuideEntryQueryResult(entry.Id, entry.Title, entry.Content))
            .ToImmutableArray();
        return new JournalGuideQueryResult(entries);
    }
}
