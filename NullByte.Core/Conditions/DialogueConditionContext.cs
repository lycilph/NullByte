using System.Collections.Immutable;

namespace NullByte.Core.Conditions;

/// <summary>
/// Tentative choices supplied while resolving one unfinished dialogue entry.
/// These values affect conditional presentation only and are never durable state.
/// </summary>
public sealed record DialogueConditionContext(
    string EntryId,
    ImmutableHashSet<string> SelectedReplyIds)
{
    public DialogueConditionContext(string entryId, IEnumerable<string> selectedReplyIds)
        : this(
            string.IsNullOrWhiteSpace(entryId)
                ? throw new ArgumentException("A dialogue entry ID is required.", nameof(entryId))
                : entryId,
            (selectedReplyIds ?? throw new ArgumentNullException(nameof(selectedReplyIds)))
                .ToImmutableHashSet(StringComparer.Ordinal))
    {
        if (SelectedReplyIds.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Dialogue reply IDs must be non-empty.", nameof(selectedReplyIds));
    }
}
