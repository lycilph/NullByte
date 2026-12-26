using NullByte.Core.Content;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class DialogueRuntime
{
    public static bool IsEntryAvailable(
        DialogueEntryDefinition entry,
        IChronicleStateView chronicle,
        IProgramStateView programs,
        ProgressionMode mode)
    {
        if (entry.Kind == DialogueEntryKind.Scene)
        {
            if (chronicle.IsDialogueEntryCompleted(entry.Id))
                return true;
            if (!chronicle.IsDialogueScenePending(entry.Id))
                return false;
        }

        return NarrativeConditionEvaluator.Evaluate(chronicle, programs, mode, entry.Requirements);
    }

    public static ImmutableArray<DialogueEntrySummaryQueryResult> GetEntries(
        GameContent content,
        IChronicleStateView chronicle,
        IProgramStateView programs,
        ProgressionMode mode)
    {
        var builder = ImmutableArray.CreateBuilder<DialogueEntrySummaryQueryResult>();
        foreach (var entry in content.Dialogues)
        {
            if (!IsEntryAvailable(entry, chronicle, programs, mode))
                continue;
            builder.Add(new DialogueEntrySummaryQueryResult(
                entry.Id,
                entry.Kind,
                entry.Act,
                entry.Category,
                entry.Title,
                chronicle.IsDialogueScenePending(entry.Id),
                chronicle.IsDialogueEntryCompleted(entry.Id)));
        }
        return builder.ToImmutable();
    }

    public static DialogueConversationQueryResult? GetConversation(
        GameContent content,
        IChronicleStateView chronicle,
        IProgramStateView programs,
        ProgressionMode mode,
        string entryId,
        IReadOnlyList<string>? selectedReplyIds)
    {
        if (string.IsNullOrWhiteSpace(entryId))
            return null;

        var entry = content.FindDialogueEntry(entryId);
        if (entry is null || !IsEntryAvailable(entry, chronicle, programs, mode))
            return null;

        var replies = selectedReplyIds ?? [];
        if (entry.Kind == DialogueEntryKind.Scene && chronicle.IsDialogueEntryCompleted(entry.Id))
            replies = chronicle.GetCommittedReplyIds(entry.Id);

        if (!ChronicleState.TryResolve(entry, replies, out var resolution))
            return null;

        var additions = resolution.Node.Additions.IsDefault
            ? ImmutableArray<string>.Empty
            : resolution.Node.Additions
                .Where(addition => NarrativeConditionEvaluator.Evaluate(
                    chronicle,
                    programs,
                    mode,
                    addition.Condition,
                    entry.Id,
                    resolution.SelectedReplyIds))
                .Select(addition => addition.Text)
                .ToImmutableArray();

        var replyOptions = resolution.IsComplete
            ? ImmutableArray<DialogueReplyOptionQueryResult>.Empty
            : resolution.Node.Replies
                .Select(reply => new DialogueReplyOptionQueryResult(reply.Id, reply.Text, reply.NextNodeId))
                .ToImmutableArray();
        return new DialogueConversationQueryResult(
            entry.Id,
            resolution.Node.Id,
            resolution.IsComplete ? resolution.TerminalText ?? resolution.Node.Text : resolution.Node.Text,
            replyOptions,
            additions,
            resolution.IsComplete);
    }
}
