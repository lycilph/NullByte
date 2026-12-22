using NullByte.Core.Content;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal sealed class ProgressionState
{
    private readonly List<NarrativeEntryState> entries = [];
    private readonly HashSet<string> permanentCompletedRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> runCompletedRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> permanentUnlocks = new(StringComparer.Ordinal);
    private readonly HashSet<string> runUnlocks = new(StringComparer.Ordinal);
    private readonly HashSet<string> discoveries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DialogueSceneState> queuedDialogueScenes = [];
    private readonly HashSet<string> completedDialogueEntries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DialogueChoiceState> dialogueChoices = [];
    private long nextEntryId = 1;

    public IReadOnlyList<NarrativeEntryState> Entries => entries;

    public IReadOnlyList<DialogueSceneState> QueuedDialogueScenes => queuedDialogueScenes;

    public IReadOnlyList<DialogueChoiceState> DialogueChoices => dialogueChoices;

    public ImmutableArray<string> EffectiveUnlocks =>
        permanentUnlocks
            .Concat(runUnlocks)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();

    public ImmutableArray<string> EffectiveDiscoveries =>
        discoveries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray();

    public ImmutableArray<string> EffectiveCompletedDialogueEntries =>
        completedDialogueEntries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray();

    public bool IsCompleted(ProgressionScope scope, string ruleId) =>
        CompletedRules(scope).Contains(ruleId);

    public void Complete(ProgressionScope scope, string ruleId) => CompletedRules(scope).Add(ruleId);

    public bool IsUnlocked(string unlockId) =>
        permanentUnlocks.Contains(unlockId) || runUnlocks.Contains(unlockId);

    public bool Grant(ProgressionScope scope, string unlockId) => Unlocks(scope).Add(unlockId);

    public NarrativeEntryState AddEntry(ProgressionScope scope, string definitionId, string text)
    {
        var entry = new NarrativeEntryState(nextEntryId++, definitionId, text, scope);
        entries.Add(entry);
        return entry;
    }

    public NarrativeEntryState? FindEntry(long entryId) =>
        entries.FirstOrDefault(entry => entry.Id == entryId);

    public bool RecordDiscovery(string discoveryId) => discoveries.Add(discoveryId);

    public bool IsDiscovered(string discoveryId) => discoveries.Contains(discoveryId);

    public bool QueueDialogueScene(string entryId, string rootNodeId)
    {
        if (completedDialogueEntries.Contains(entryId) ||
            FindQueuedDialogueScene(entryId) is not null)
        {
            return false;
        }

        queuedDialogueScenes.Add(new DialogueSceneState(entryId, rootNodeId));
        return true;
    }

    public DialogueSceneState? FindQueuedDialogueScene(string entryId) =>
        queuedDialogueScenes.FirstOrDefault(scene =>
            string.Equals(scene.EntryId, entryId, StringComparison.OrdinalIgnoreCase));

    public void AdvanceDialogueScene(DialogueSceneState scene, string nextNodeId) =>
        scene.NodeId = nextNodeId;

    public void RecordDialogueChoice(string entryId, string nodeId, string replyId)
    {
        if (dialogueChoices.Any(choice =>
                string.Equals(choice.EntryId, entryId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(choice.NodeId, nodeId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(choice.ReplyId, replyId, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        dialogueChoices.Add(new DialogueChoiceState(entryId, nodeId, replyId));
    }

    public bool CompleteDialogueEntry(string entryId)
    {
        var scene = FindQueuedDialogueScene(entryId);
        if (scene is null)
            return false;

        queuedDialogueScenes.Remove(scene);
        return completedDialogueEntries.Add(entryId);
    }

    public bool IsDialogueEntryCompleted(string entryId) => completedDialogueEntries.Contains(entryId);

    internal static void ValidateSnapshot(SnapshotProgression? progression, SnapshotValidationContext context)
    {
        if (progression is null)
            throw new ArgumentException("Save snapshot is missing progression state.");
        if (progression.PermanentCompletedRules.IsDefault ||
            progression.RunCompletedRules.IsDefault ||
            progression.PermanentUnlocks.IsDefault ||
            progression.RunUnlocks.IsDefault ||
            progression.Entries.IsDefault ||
            progression.Discoveries.IsDefault ||
            progression.QueuedDialogueScenes.IsDefault ||
            progression.CompletedDialogueEntries.IsDefault ||
            progression.DialogueChoices.IsDefault)
        {
            throw new ArgumentException("Save snapshot is missing progression collections.");
        }

        ValidateRuleIds(progression.PermanentCompletedRules, "permanent");
        ValidateRuleIds(progression.RunCompletedRules, "run");
        ValidateUnlockIds(progression.PermanentUnlocks, "permanent");
        ValidateUnlockIds(progression.RunUnlocks, "run");

        var entryIds = new HashSet<long>();
        long highestEntryId = 0;
        foreach (var entry in progression.Entries)
        {
            if (entry is null)
                throw new ArgumentException("Save snapshot contains a null narrative entry.");
            if (entry.Id <= 0 || !entryIds.Add(entry.Id))
                throw new ArgumentException($"Save snapshot contains invalid or duplicate narrative entry ID {entry.Id}.");
            if (string.IsNullOrWhiteSpace(entry.DefinitionId))
                throw new ArgumentException("Save snapshot narrative entries require a definition ID.");
            if (string.IsNullOrWhiteSpace(entry.Text))
                throw new ArgumentException("Save snapshot narrative entries require text.");
            if (!Enum.IsDefined(entry.Scope))
                throw new ArgumentException($"Save snapshot narrative entry {entry.Id} has an unknown scope.");
            highestEntryId = Math.Max(highestEntryId, entry.Id);
        }

        if (progression.NextEntryId < 1 || progression.NextEntryId <= highestEntryId)
            throw new ArgumentException("Save snapshot next narrative entry ID is invalid.");

        ValidateDiscoveries(progression.Discoveries);
        ValidateQueuedDialogueScenes(progression.QueuedDialogueScenes, progression.CompletedDialogueEntries, context.Content);
        ValidateCompletedDialogueEntries(progression.CompletedDialogueEntries, context.Content);
        ValidateDialogueChoices(progression.DialogueChoices, context.Content);
    }

    private static void ValidateDiscoveries(ImmutableArray<string> discoveryIds)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var discoveryId in discoveryIds)
        {
            if (string.IsNullOrWhiteSpace(discoveryId))
                throw new ArgumentException("Save snapshot contains an empty discovery ID.");
            if (!seen.Add(discoveryId))
                throw new ArgumentException($"Save snapshot contains duplicate discovery '{discoveryId}'.");
        }
    }

    private static void ValidateQueuedDialogueScenes(
        ImmutableArray<SnapshotDialogueScene> scenes,
        ImmutableArray<string> completedEntries,
        GameContent content)
    {
        var completed = completedEntries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var scene in scenes)
        {
            if (scene is null)
                throw new ArgumentException("Save snapshot contains a null queued dialogue scene.");
            if (string.IsNullOrWhiteSpace(scene.EntryId))
                throw new ArgumentException("Save snapshot queued dialogue scenes require an entry ID.");
            if (!seen.Add(scene.EntryId))
                throw new ArgumentException($"Save snapshot contains duplicate queued dialogue scene '{scene.EntryId}'.");
            if (completed.Contains(scene.EntryId))
                throw new ArgumentException($"Save snapshot dialogue entry '{scene.EntryId}' is both queued and completed.");
            var entry = content.FindDialogueEntry(scene.EntryId)
                ?? throw new ArgumentException($"Save snapshot queued dialogue entry '{scene.EntryId}' does not exist.");
            if (string.IsNullOrWhiteSpace(scene.NodeId) || FindNode(entry, scene.NodeId) is null)
            {
                throw new ArgumentException(
                    $"Save snapshot queued dialogue scene '{scene.EntryId}' has an invalid node '{scene.NodeId}'.");
            }
        }
    }

    private static void ValidateCompletedDialogueEntries(ImmutableArray<string> completedEntries, GameContent content)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entryId in completedEntries)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                throw new ArgumentException("Save snapshot contains an empty completed dialogue entry ID.");
            if (!seen.Add(entryId))
                throw new ArgumentException($"Save snapshot contains duplicate completed dialogue entry '{entryId}'.");
            if (content.FindDialogueEntry(entryId) is null)
                throw new ArgumentException($"Save snapshot completed dialogue entry '{entryId}' does not exist.");
        }
    }

    private static void ValidateDialogueChoices(ImmutableArray<SnapshotDialogueChoice> choices, GameContent content)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var choice in choices)
        {
            if (choice is null)
                throw new ArgumentException("Save snapshot contains a null dialogue choice.");
            if (string.IsNullOrWhiteSpace(choice.EntryId) ||
                string.IsNullOrWhiteSpace(choice.NodeId) ||
                string.IsNullOrWhiteSpace(choice.ReplyId))
            {
                throw new ArgumentException("Save snapshot dialogue choices require entry, node and reply IDs.");
            }

            var entry = content.FindDialogueEntry(choice.EntryId)
                ?? throw new ArgumentException($"Save snapshot dialogue choice references unknown dialogue entry '{choice.EntryId}'.");
            var node = FindNode(entry, choice.NodeId)
                ?? throw new ArgumentException($"Save snapshot dialogue choice references unknown node '{choice.NodeId}'.");
            var reply = FindReply(node, choice.ReplyId)
                ?? throw new ArgumentException($"Save snapshot dialogue choice references unknown reply '{choice.ReplyId}'.");
            var key = $"{entry.Id}|{node.Id}|{reply.Id}";
            if (!seen.Add(key))
                throw new ArgumentException($"Save snapshot contains duplicate dialogue choice '{key}'.");
        }
    }

    internal static DialogueNodeDefinition? FindNode(DialogueEntryDefinition entry, string nodeId) =>
        entry.Nodes.FirstOrDefault(node =>
            node is not null && string.Equals(node.Id, nodeId, StringComparison.OrdinalIgnoreCase));

    internal static DialogueReplyDefinition? FindReply(DialogueNodeDefinition node, string replyId) =>
        node.Replies.FirstOrDefault(reply =>
            reply is not null && string.Equals(reply.Id, replyId, StringComparison.OrdinalIgnoreCase));

    private static void ValidateRuleIds(ImmutableArray<string> ruleIds, string scope)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ruleId in ruleIds)
        {
            if (string.IsNullOrWhiteSpace(ruleId))
                throw new ArgumentException($"Save snapshot contains an empty {scope} completed rule ID.");
            if (!seen.Add(ruleId))
                throw new ArgumentException($"Save snapshot contains duplicate {scope} completed rule '{ruleId}'.");
        }
    }

    private static void ValidateUnlockIds(ImmutableArray<string> unlockIds, string scope)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unlockId in unlockIds)
        {
            if (string.IsNullOrWhiteSpace(unlockId))
                throw new ArgumentException($"Save snapshot contains an empty {scope} unlock ID.");
            if (!seen.Add(unlockId))
                throw new ArgumentException($"Save snapshot contains duplicate {scope} unlock '{unlockId}'.");
        }
    }

    public SnapshotProgression Capture() => new(
        permanentCompletedRules.Order(StringComparer.Ordinal).ToImmutableArray(),
        runCompletedRules.Order(StringComparer.Ordinal).ToImmutableArray(),
        permanentUnlocks.Order(StringComparer.Ordinal).ToImmutableArray(),
        runUnlocks.Order(StringComparer.Ordinal).ToImmutableArray(),
        nextEntryId,
        entries
            .Select(entry => new SnapshotNarrativeEntry(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Scope,
                entry.Seen))
            .ToImmutableArray(),
        discoveries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        queuedDialogueScenes
            .Select(scene => new SnapshotDialogueScene(scene.EntryId, scene.NodeId))
            .ToImmutableArray(),
        completedDialogueEntries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        dialogueChoices
            .Select(choice => new SnapshotDialogueChoice(choice.EntryId, choice.NodeId, choice.ReplyId))
            .ToImmutableArray());

    public void Restore(SnapshotProgression snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        permanentCompletedRules.Clear();
        runCompletedRules.Clear();
        permanentUnlocks.Clear();
        runUnlocks.Clear();
        entries.Clear();
        discoveries.Clear();
        queuedDialogueScenes.Clear();
        completedDialogueEntries.Clear();
        dialogueChoices.Clear();

        foreach (var ruleId in snapshot.PermanentCompletedRules)
            permanentCompletedRules.Add(ruleId);
        foreach (var ruleId in snapshot.RunCompletedRules)
            runCompletedRules.Add(ruleId);
        foreach (var unlockId in snapshot.PermanentUnlocks)
            permanentUnlocks.Add(unlockId);
        foreach (var unlockId in snapshot.RunUnlocks)
            runUnlocks.Add(unlockId);
        foreach (var saved in snapshot.Entries)
        {
            var entry = new NarrativeEntryState(saved.Id, saved.DefinitionId, saved.Text, saved.Scope)
            {
                Seen = saved.Seen
            };
            entries.Add(entry);
        }
        foreach (var discovery in snapshot.Discoveries)
            discoveries.Add(discovery);
        foreach (var scene in snapshot.QueuedDialogueScenes)
            queuedDialogueScenes.Add(new DialogueSceneState(scene.EntryId, scene.NodeId));
        foreach (var entry in snapshot.CompletedDialogueEntries)
            completedDialogueEntries.Add(entry);
        foreach (var choice in snapshot.DialogueChoices)
            dialogueChoices.Add(new DialogueChoiceState(choice.EntryId, choice.NodeId, choice.ReplyId));

        nextEntryId = snapshot.NextEntryId;
    }

    public PermanentProgression CapturePermanent() => new(
        permanentCompletedRules.Order(StringComparer.Ordinal).ToImmutableArray(),
        permanentUnlocks.Order(StringComparer.Ordinal).ToImmutableArray(),
        nextEntryId,
        entries
            .Where(entry => entry.Scope == ProgressionScope.Permanent)
            .Select(entry => new PermanentNarrativeEntry(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Seen))
            .ToImmutableArray(),
        discoveries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        completedDialogueEntries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        dialogueChoices.ToImmutableArray());

    public void ReplacePermanent(PermanentProgression permanent)
    {
        ArgumentNullException.ThrowIfNull(permanent);

        permanentCompletedRules.Clear();
        permanentUnlocks.Clear();
        entries.RemoveAll(entry => entry.Scope == ProgressionScope.Permanent);
        discoveries.Clear();
        completedDialogueEntries.Clear();
        dialogueChoices.Clear();

        foreach (var ruleId in permanent.CompletedRules)
            permanentCompletedRules.Add(ruleId);
        foreach (var unlockId in permanent.Unlocks)
            permanentUnlocks.Add(unlockId);
        foreach (var saved in permanent.Entries)
        {
            entries.Add(new NarrativeEntryState(saved.Id, saved.DefinitionId, saved.Text, ProgressionScope.Permanent)
            {
                Seen = saved.Seen
            });
        }
        foreach (var discovery in permanent.Discoveries)
            discoveries.Add(discovery);
        foreach (var entry in permanent.CompletedDialogueEntries)
            completedDialogueEntries.Add(entry);
        foreach (var choice in permanent.DialogueChoices)
            dialogueChoices.Add(choice);

        nextEntryId = permanent.NextEntryId;
    }

    private HashSet<string> CompletedRules(ProgressionScope scope) => scope switch
    {
        ProgressionScope.Run => runCompletedRules,
        ProgressionScope.Permanent => permanentCompletedRules,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown progression scope.")
    };

    private HashSet<string> Unlocks(ProgressionScope scope) => scope switch
    {
        ProgressionScope.Run => runUnlocks,
        ProgressionScope.Permanent => permanentUnlocks,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown progression scope.")
    };
}
