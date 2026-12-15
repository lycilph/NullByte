using System.Collections.Immutable;

namespace NullByte.Domain.Narrative;

/// <summary>
/// Durable dialogue progress for a game run. In-progress conversations and tentative
/// replies deliberately do not belong here; only successfully completed reply paths are recorded.
/// </summary>
public sealed class DialogueHistoryState
{
    private readonly HashSet<string> completedEntryIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DialogueChoiceSet> committedChoices = new(StringComparer.Ordinal);
    private readonly HashSet<string> pendingSceneIds = new(StringComparer.Ordinal);

    public DialogueHistoryState(
        IEnumerable<string>? completedEntryIds = null,
        IEnumerable<DialogueChoiceSet>? committedChoices = null,
        IEnumerable<string>? pendingSceneIds = null)
    {
        if (completedEntryIds is not null)
        {
            foreach (var entryId in completedEntryIds)
            {
                ValidateId(entryId, nameof(completedEntryIds));
                if (!this.completedEntryIds.Add(entryId))
                    throw new ArgumentException($"Dialogue entry '{entryId}' is duplicated.", nameof(completedEntryIds));
            }
        }

        if (committedChoices is not null)
        {
            foreach (var choiceSet in committedChoices)
            {
                ArgumentNullException.ThrowIfNull(choiceSet);
                ValidateId(choiceSet.EntryId, nameof(committedChoices));
                if (!this.committedChoices.TryAdd(choiceSet.EntryId, new DialogueChoiceSet(choiceSet.EntryId, NormalizeChoices(choiceSet.ReplyIds, nameof(committedChoices)))))
                    throw new ArgumentException($"Dialogue choices for '{choiceSet.EntryId}' are duplicated.", nameof(committedChoices));
                this.completedEntryIds.Add(choiceSet.EntryId);
            }
        }

        if (pendingSceneIds is not null)
        {
            foreach (var sceneId in pendingSceneIds)
            {
                ValidateId(sceneId, nameof(pendingSceneIds));
                if (this.completedEntryIds.Contains(sceneId))
                    throw new ArgumentException($"Completed dialogue entry '{sceneId}' cannot also be pending.", nameof(pendingSceneIds));
                if (!this.pendingSceneIds.Add(sceneId))
                    throw new ArgumentException($"Pending Scene '{sceneId}' is duplicated.", nameof(pendingSceneIds));
            }
        }
    }

    public ImmutableArray<string> CompletedEntryIds =>
        completedEntryIds.Order(StringComparer.Ordinal).ToImmutableArray();

    public ImmutableArray<DialogueChoiceSet> CommittedChoices =>
        committedChoices.Values.OrderBy(choice => choice.EntryId, StringComparer.Ordinal).ToImmutableArray();

    public ImmutableArray<string> PendingSceneIds =>
        pendingSceneIds.Order(StringComparer.Ordinal).ToImmutableArray();

    public bool IsEntryCompleted(string entryId) =>
        !string.IsNullOrWhiteSpace(entryId) && completedEntryIds.Contains(entryId);

    public bool IsScenePending(string sceneId) =>
        !string.IsNullOrWhiteSpace(sceneId) && pendingSceneIds.Contains(sceneId);

    public ImmutableArray<string> GetCommittedReplyIds(string entryId) =>
        committedChoices.TryGetValue(entryId, out var choices) ? choices.ReplyIds : [];

    /// <summary>Queues a Scene once. A completed Scene can never become pending again in this run.</summary>
    public bool MarkScenePending(string sceneId)
    {
        ValidateId(sceneId, nameof(sceneId));
        return !completedEntryIds.Contains(sceneId) && pendingSceneIds.Add(sceneId);
    }

    /// <summary>
    /// Commits a fully validated reply path. Topic replay replaces its previous choices;
    /// a Scene is completed only once and retains its original committed choices.
    /// </summary>
    public bool CompleteEntry(string entryId, bool isScene, IEnumerable<string> replyIds)
    {
        ValidateId(entryId, nameof(entryId));
        ArgumentNullException.ThrowIfNull(replyIds);
        var choices = NormalizeChoices(replyIds, nameof(replyIds));

        if (isScene && completedEntryIds.Contains(entryId))
            return false;

        completedEntryIds.Add(entryId);
        committedChoices[entryId] = new DialogueChoiceSet(entryId, choices);
        pendingSceneIds.Remove(entryId);
        return true;
    }

    private static ImmutableArray<string> NormalizeChoices(IEnumerable<string> replyIds, string parameterName)
    {
        var choices = replyIds.ToImmutableArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var replyId in choices)
        {
            ValidateId(replyId, parameterName);
            if (!seen.Add(replyId))
                throw new ArgumentException($"Dialogue reply '{replyId}' is duplicated.", parameterName);
        }

        return choices;
    }

    private static void ValidateId(string id, string parameterName) =>
        ArgumentException.ThrowIfNullOrWhiteSpace(id, parameterName);
}

/// <summary>The committed player reply path for one completed dialogue entry.</summary>
public sealed record DialogueChoiceSet(string EntryId, ImmutableArray<string> ReplyIds);
