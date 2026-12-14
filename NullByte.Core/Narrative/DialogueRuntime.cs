using System.Collections.Immutable;
using NullByte.Core.Conditions;
using NullByte.Core.Gameplay;
using NullByte.Domain;

namespace NullByte.Core.Narrative;

/// <summary>
/// Resolves authored dialogue against the authoritative game state. It has no active-session
/// state: tentative reply paths are supplied by the caller and only completion mutates history.
/// </summary>
public sealed class DialogueRuntime(NarrativeCatalog catalog, CapabilityAvailability capabilities)
{
    private readonly NarrativeCatalog catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly CapabilityAvailability capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));

    public ImmutableArray<DialogueEntrySummary> GetEntries(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return catalog.DialogueEntries
            .Where(entry => IsEntryAvailable(state, entry, DialogueConditionContextForEmpty(entry.Id)))
            .Select(entry => new DialogueEntrySummary(
                entry.Id,
                entry.Kind,
                entry.Act,
                entry.Category,
                entry.Title,
                state.DialogueHistory.IsScenePending(entry.Id),
                state.DialogueHistory.IsEntryCompleted(entry.Id)))
            .ToImmutableArray();
    }

    public DialogueConversationView? GetConversation(
        GameState state,
        string entryId,
        ImmutableArray<string> selectedReplyIds)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (string.IsNullOrWhiteSpace(entryId) || selectedReplyIds.IsDefault)
            return null;

        var entry = FindEntry(entryId);
        if (entry is null || !IsEntryAvailable(state, entry, DialogueConditionContextForEmpty(entry.Id)))
            return null;

        // Completed Scenes are replayed from their original committed choices. Topics
        // remain freely replayable with a new tentative path.
        if (entry.Kind == DialogueEntryKind.Scene && state.DialogueHistory.IsEntryCompleted(entry.Id))
            selectedReplyIds = state.DialogueHistory.GetCommittedReplyIds(entry.Id);

        if (!TryResolve(entry, selectedReplyIds, out var resolution))
            return null;

        var context = new DialogueConditionContext(entry.Id, resolution.SelectedReplyIds);
        var additions = resolution.IsComplete
            ? ImmutableArray<string>.Empty
            : resolution.Node.Additions
                .Where(addition => capabilities.IsConditionMet(state, addition.Condition, context))
                .Select(addition => addition.Text)
                .ToImmutableArray();

        return new DialogueConversationView(
            entry.Id,
            resolution.Node.Id,
            resolution.IsComplete ? resolution.TerminalText! : resolution.Node.Text,
            resolution.IsComplete
                ? ImmutableArray<DialogueReplyOption>.Empty
                : resolution.Node.Replies
                    .Select(reply => new DialogueReplyOption(reply.Id, reply.Text, reply.NextNodeId))
                    .ToImmutableArray(),
            additions,
            resolution.IsComplete);
    }

    public bool TryComplete(
        GameState state,
        string entryId,
        DialogueEntryKind kind,
        ImmutableArray<string> selectedReplyIds,
        out string rejectionCode,
        out string rejectionMessage)
    {
        ArgumentNullException.ThrowIfNull(state);
        rejectionCode = "dialogue-invalid-path";
        rejectionMessage = "The selected dialogue path is not a valid completed conversation.";

        if (string.IsNullOrWhiteSpace(entryId) || selectedReplyIds.IsDefault)
            return false;

        var entry = FindEntry(entryId);
        if (entry is null || entry.Kind != kind)
        {
            rejectionCode = "dialogue-entry-not-found";
            rejectionMessage = "The dialogue entry does not exist or its kind does not match.";
            return false;
        }

        if (entry.Kind == DialogueEntryKind.Scene)
        {
            if (state.DialogueHistory.IsEntryCompleted(entry.Id))
            {
                rejectionCode = "dialogue-scene-completed";
                rejectionMessage = "This Scene has already been completed.";
                return false;
            }

            if (!state.DialogueHistory.IsScenePending(entry.Id))
            {
                rejectionCode = "dialogue-scene-not-pending";
                rejectionMessage = "This Scene is not currently pending.";
                return false;
            }
        }

        if (!IsEntryAvailable(state, entry, DialogueConditionContextForEmpty(entry.Id)) ||
            !TryResolve(entry, selectedReplyIds, out var resolution) ||
            !resolution.IsComplete)
            return false;

        // All authored reply IDs and the terminal transition have been validated before mutation.
        var changed = state.DialogueHistory.CompleteEntry(
            entry.Id,
            entry.Kind == DialogueEntryKind.Scene,
            resolution.SelectedReplyIds);

        if (!changed && entry.Kind == DialogueEntryKind.Scene)
        {
            rejectionCode = "dialogue-scene-completed";
            rejectionMessage = "This Scene has already been completed.";
            return false;
        }

        rejectionCode = string.Empty;
        rejectionMessage = string.Empty;
        return true;
    }

    private bool IsEntryAvailable(GameState state, DialogueEntry entry, DialogueConditionContext context)
    {
        if (entry.Kind == DialogueEntryKind.Scene)
        {
            if (state.DialogueHistory.IsEntryCompleted(entry.Id))
                return true;

            if (!state.DialogueHistory.IsScenePending(entry.Id))
                return false;
        }

        return capabilities.IsConditionMet(state, entry.Requirements, context);
    }

    private DialogueEntry? FindEntry(string entryId) =>
        catalog.DialogueEntries.FirstOrDefault(entry => entry.Id.Equals(entryId, StringComparison.Ordinal));

    private static DialogueConditionContext DialogueConditionContextForEmpty(string entryId) =>
        new(entryId, ImmutableArray<string>.Empty);

    private static bool TryResolve(
        DialogueEntry entry,
        ImmutableArray<string> selectedReplyIds,
        out DialogueResolution resolution)
    {
        resolution = default!;
        if (selectedReplyIds.Any(string.IsNullOrWhiteSpace) ||
            selectedReplyIds.Distinct(StringComparer.Ordinal).Count() != selectedReplyIds.Length)
            return false;

        var nodes = entry.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        if (!nodes.TryGetValue(entry.RootNodeId, out var current))
            return false;

        var selected = ImmutableArray.CreateBuilder<string>(selectedReplyIds.Length);
        for (var index = 0; index < selectedReplyIds.Length; index++)
        {
            var replyId = selectedReplyIds[index];
            var reply = current.Replies.FirstOrDefault(candidate =>
                candidate.Id.Equals(replyId, StringComparison.Ordinal));
            if (reply is null)
                return false;

            selected.Add(reply.Id);
            if (reply.NextNodeId is null)
            {
                if (index != selectedReplyIds.Length - 1)
                    return false;

                resolution = new DialogueResolution(current, selected.ToImmutable(), true, reply.Text);
                return true;
            }

            if (!nodes.TryGetValue(reply.NextNodeId, out current!))
                return false;
        }

        // A node with no replies is a terminal node. This supports authored
        // conversations whose final response is represented as a node rather than
        // as a reply with a null NextNodeId (including single-node Topics).
        var isLeaf = current.Replies.IsEmpty;
        resolution = new DialogueResolution(
            current,
            selected.ToImmutable(),
            isLeaf,
            isLeaf ? current.Text : null);
        return true;
    }

    private sealed record DialogueResolution(
        DialogueNode Node,
        ImmutableArray<string> SelectedReplyIds,
        bool IsComplete,
        string? TerminalText);
}
