using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<bool> Handle(MarkNarrativeSeenCommand command, Actor actor)
    {
        var entry = state.Chronicle.FindEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "narrative-entry-not-found",
                $"Narrative entry {command.EntryId} does not exist.");
        }

        entry.Seen = true;
        return CommandResult<bool>.Success(true);
    }

    private CommandResult<bool> Handle(ChooseDialogueReplyCommand command, Actor actor)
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

        var entry = state.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        var scene = state.Chronicle.FindQueuedDialogueScene(entry.Id);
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

        state.Chronicle.RecordDialogueChoice(entry.Id, node.Id, reply.Id);
        state.Chronicle.AdvanceDialogueScene(scene, reply.NextNodeId);
        Emit(new DialogueReplyChosen(entry.Id, node.Id, reply.Id, reply.NextNodeId));
        return CommandResult<bool>.Success(true);
    }

    private CommandResult<bool> Handle(CompleteDialogueEntryCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.EntryId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                "A dialogue entry ID is required.");
        }

        var entry = state.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        var scene = state.Chronicle.FindQueuedDialogueScene(entry.Id);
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

        if (!state.Chronicle.CompleteDialogueEntry(entry.Id))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        Emit(new DialogueEntryCompleted(entry.Id));
        return CommandResult<bool>.Success(true);
    }

    private JournalGuideView Handle(GetJournalGuideQuery query)
    {
        var entries = state.Content.JournalGuideEntries
            .Where(entry =>
                entry.RequiredUnlockIds.IsDefaultOrEmpty ||
                entry.RequiredUnlockIds.All(state.Chronicle.IsUnlocked))
            .Select(entry => new JournalGuideEntryView(entry.Id, entry.Title, entry.Content))
            .ToImmutableArray();
        return new JournalGuideView(entries);
    }
}
