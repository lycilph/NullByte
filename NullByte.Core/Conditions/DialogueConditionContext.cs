using System.Collections.Immutable;

namespace NullByte.Core.Conditions;

/// <summary>
/// Tentative choices supplied while resolving one unfinished dialogue entry.
/// These values affect conditional presentation only and are never durable state.
/// </summary>
public sealed record DialogueConditionContext
{
    public DialogueConditionContext(string entryId, IEnumerable<string> selectedReplyIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entryId);
        ArgumentNullException.ThrowIfNull(selectedReplyIds);

        var replies = selectedReplyIds.ToArray();
        if (replies.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Dialogue reply IDs must be non-empty.", nameof(selectedReplyIds));
        if (replies.Distinct(StringComparer.Ordinal).Count() != replies.Length)
            throw new ArgumentException("Dialogue reply IDs must be unique.", nameof(selectedReplyIds));

        EntryId = entryId;
        SelectedReplyIds = replies.ToImmutableHashSet(StringComparer.Ordinal);
    }

    public string EntryId { get; }

    public ImmutableHashSet<string> SelectedReplyIds { get; }
}
