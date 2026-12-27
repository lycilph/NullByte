using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Chronicle;

internal sealed class ChronicleState : IChronicleStateView
{
    private readonly List<NarrativeEntryState> entries = [];
    private readonly HashSet<string> permanentCompletedRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> runCompletedRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> permanentUnlocks = new(StringComparer.Ordinal);
    private readonly HashSet<string> runUnlocks = new(StringComparer.Ordinal);
    private readonly HashSet<string> discoveries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DialogueSceneState> queuedDialogueScenes = [];
    private readonly HashSet<string> completedDialogueEntries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImmutableArray<string>> dialoguePaths =
        new(StringComparer.OrdinalIgnoreCase);
    private long nextEntryId = 1;

    public IReadOnlyList<NarrativeEntryState> Entries => entries;

    public IReadOnlyList<DialogueSceneState> QueuedDialogueScenes => queuedDialogueScenes;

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

    public bool IsCompleted(Lifetime lifetime, string ruleId) =>
        CompletedRules(lifetime).Contains(ruleId);

    public bool IsRuleCompleted(Lifetime lifetime, string ruleId) =>
        IsCompleted(lifetime, ruleId);

    public void Complete(Lifetime lifetime, string ruleId) => CompletedRules(lifetime).Add(ruleId);

    public bool IsUnlocked(string unlockId) =>
        permanentUnlocks.Contains(unlockId) || runUnlocks.Contains(unlockId);

    public bool Grant(Lifetime lifetime, string unlockId) => Unlocks(lifetime).Add(unlockId);

    public NarrativeEntryState AddEntry(Lifetime lifetime, string definitionId, string text)
    {
        var entry = new NarrativeEntryState(nextEntryId++, definitionId, text, lifetime);
        entries.Add(entry);
        return entry;
    }

    public NarrativeEntryState? FindEntry(long entryId) =>
        entries.FirstOrDefault(entry => entry.Id == entryId);

    public bool RecordDiscovery(string discoveryId) => discoveries.Add(discoveryId);

    public bool IsDiscovered(string discoveryId) => discoveries.Contains(discoveryId);

    public bool IsDiscoveryRecorded(string discoveryId) => IsDiscovered(discoveryId);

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

    public bool IsDialogueScenePending(string entryId) =>
        FindQueuedDialogueScene(entryId) is not null;

    public bool RemoveQueuedDialogueScene(string entryId)
    {
        var scene = FindQueuedDialogueScene(entryId);
        return scene is not null && queuedDialogueScenes.Remove(scene);
    }

    internal void ClearQueuedDialogueScenes() => queuedDialogueScenes.Clear();

    public void AdvanceDialogueScene(DialogueSceneState scene, string? nextNodeId)
    {
        if (nextNodeId is not null)
            scene.NodeId = nextNodeId;
    }

    public bool CompleteDialogueEntry(string entryId, ImmutableArray<string> replyIds)
    {
        var wasPending = RemoveQueuedDialogueScene(entryId);
        var wasCompleted = completedDialogueEntries.Add(entryId);
        dialoguePaths[entryId] = replyIds.IsDefault ? [] : replyIds;
        return wasPending || wasCompleted;
    }

    public bool CompleteDialogueEntry(string entryId) =>
        CompleteDialogueEntry(entryId, ImmutableArray<string>.Empty);

    public bool IsDialogueEntryCompleted(string entryId) => completedDialogueEntries.Contains(entryId);

    public ImmutableArray<string> GetCommittedReplyIds(string entryId) =>
        dialoguePaths.TryGetValue(entryId, out var path) ? path : [];

    public bool HasRecordedChoice(string entryId, string replyId) =>
        dialoguePaths.TryGetValue(entryId, out var path) &&
        path.Any(id => string.Equals(id, replyId, StringComparison.OrdinalIgnoreCase));

    internal ImmutableArray<DialoguePathState> CaptureDialoguePaths() =>
        completedDialogueEntries
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(entryId => new DialoguePathState(entryId, GetCommittedReplyIds(entryId)))
            .ToImmutableArray();

    internal static void ValidateSnapshot(SnapshotChronicle? chronicle, SnapshotValidationContext context)
    {
        if (chronicle is null)
            throw new ArgumentException("Save snapshot is missing chronicle state.");
        if (chronicle.PermanentCompletedRules.IsDefault ||
            chronicle.RunCompletedRules.IsDefault ||
            chronicle.PermanentUnlocks.IsDefault ||
            chronicle.RunUnlocks.IsDefault ||
            chronicle.Entries.IsDefault ||
            chronicle.Discoveries.IsDefault ||
            chronicle.QueuedDialogueScenes.IsDefault ||
            chronicle.CompletedDialogueEntries.IsDefault ||
            chronicle.DialoguePaths.IsDefault)
        {
            throw new ArgumentException("Save snapshot is missing chronicle collections.");
        }

        ValidateRuleIds(chronicle.PermanentCompletedRules, "permanent");
        ValidateRuleIds(chronicle.RunCompletedRules, "run");
        ValidateUnlockIds(chronicle.PermanentUnlocks, "permanent");
        ValidateUnlockIds(chronicle.RunUnlocks, "run");

        var entryIds = new HashSet<long>();
        long highestEntryId = 0;
        foreach (var entry in chronicle.Entries)
        {
            if (entry is null)
                throw new ArgumentException("Save snapshot contains a null narrative entry.");
            if (entry.Id <= 0 || !entryIds.Add(entry.Id))
                throw new ArgumentException($"Save snapshot contains invalid or duplicate narrative entry ID {entry.Id}.");
            if (string.IsNullOrWhiteSpace(entry.DefinitionId))
                throw new ArgumentException("Save snapshot narrative entries require a definition ID.");
            if (string.IsNullOrWhiteSpace(entry.Text))
                throw new ArgumentException("Save snapshot narrative entries require text.");
            if (!Enum.IsDefined(entry.Lifetime))
                throw new ArgumentException($"Save snapshot narrative entry {entry.Id} has an unknown lifetime.");
            highestEntryId = Math.Max(highestEntryId, entry.Id);
        }

        if (chronicle.NextEntryId < 1 || chronicle.NextEntryId <= highestEntryId)
            throw new ArgumentException("Save snapshot next narrative entry ID is invalid.");

        ValidateDiscoveries(chronicle.Discoveries);
        ValidateQueuedDialogueScenes(chronicle.QueuedDialogueScenes, chronicle.CompletedDialogueEntries, context.Content);
        ValidateCompletedDialogueEntries(chronicle.CompletedDialogueEntries, context.Content);
        ValidateDialoguePaths(chronicle.DialoguePaths, chronicle.CompletedDialogueEntries, context.Content);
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
            if (entry.Kind != DialogueEntryKind.Scene)
                throw new ArgumentException($"Save snapshot queued dialogue entry '{scene.EntryId}' is not a scene.");
            if (string.IsNullOrWhiteSpace(scene.NodeId) || FindNode(entry, scene.NodeId) is null)
            {
                throw new ArgumentException(
                    $"Save snapshot queued dialogue scene '{scene.EntryId}' has an invalid node '{scene.NodeId}'.");
            }
            if (scene.Announced is null)
            {
                throw new ArgumentException(
                    $"Save snapshot queued dialogue scene '{scene.EntryId}' is missing its announced state.");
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

    private static void ValidateDialoguePaths(
        ImmutableArray<SnapshotDialoguePath> paths,
        ImmutableArray<string> completedEntries,
        GameContent content)
    {
        var completed = completedEntries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (path is null)
                throw new ArgumentException("Save snapshot contains a null dialogue path.");
            if (string.IsNullOrWhiteSpace(path.EntryId))
                throw new ArgumentException("Save snapshot dialogue paths require an entry ID.");
            if (!seen.Add(path.EntryId))
                throw new ArgumentException($"Save snapshot contains duplicate dialogue path for '{path.EntryId}'.");
            if (!completed.Contains(path.EntryId))
                throw new ArgumentException($"Save snapshot dialogue path '{path.EntryId}' is not a completed entry.");
            var entry = content.FindDialogueEntry(path.EntryId)
                ?? throw new ArgumentException($"Save snapshot dialogue path references unknown entry '{path.EntryId}'.");
            if (path.ReplyIds.IsDefault)
                throw new ArgumentException($"Save snapshot dialogue path '{path.EntryId}' is missing reply IDs.");
            if (!TryResolve(entry, path.ReplyIds, out var resolution) || !resolution.IsComplete)
            {
                throw new ArgumentException(
                    $"Save snapshot dialogue path for '{path.EntryId}' is not a valid completed path.");
            }
        }

        foreach (var entryId in completed)
        {
            if (!seen.Contains(entryId))
                throw new ArgumentException($"Save snapshot completed dialogue entry '{entryId}' is missing its path.");
        }
    }

    internal static DialogueNodeDefinition? FindNode(DialogueEntryDefinition entry, string nodeId) =>
        entry.Nodes.FirstOrDefault(node =>
            node is not null && string.Equals(node.Id, nodeId, StringComparison.OrdinalIgnoreCase));

    internal static DialogueReplyDefinition? FindReply(DialogueNodeDefinition node, string replyId) =>
        node.Replies.FirstOrDefault(reply =>
            reply is not null && string.Equals(reply.Id, replyId, StringComparison.OrdinalIgnoreCase));

    internal static bool TryResolve(
        DialogueEntryDefinition entry,
        IReadOnlyList<string>? selectedReplyIds,
        out DialogueResolution resolution)
    {
        resolution = default!;
        var replies = selectedReplyIds ?? [];
        if (replies.Any(string.IsNullOrWhiteSpace) ||
            replies.Distinct(StringComparer.OrdinalIgnoreCase).Count() != replies.Count)
        {
            return false;
        }

        var root = FindNode(entry, entry.RootNodeId);
        if (root is null)
            return false;

        var current = root;
        var selected = ImmutableArray.CreateBuilder<string>(replies.Count);
        for (var index = 0; index < replies.Count; index++)
        {
            var replyId = replies[index];
            var reply = FindReply(current, replyId);
            if (reply is null)
                return false;

            selected.Add(reply.Id);
            if (reply.NextNodeId is null)
            {
                if (index != replies.Count - 1)
                    return false;

                resolution = new DialogueResolution(current, selected.ToImmutable(), true, reply.Text);
                return true;
            }

            var next = FindNode(entry, reply.NextNodeId);
            if (next is null)
                return false;
            current = next;
        }

        var isLeaf = current.Replies.IsEmpty;
        resolution = new DialogueResolution(
            current,
            selected.ToImmutable(),
            isLeaf,
            isLeaf ? current.Text : null);
        return true;
    }

    private static void ValidateRuleIds(ImmutableArray<string> ruleIds, string lifetimeName)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ruleId in ruleIds)
        {
            if (string.IsNullOrWhiteSpace(ruleId))
                throw new ArgumentException($"Save snapshot contains an empty {lifetimeName} completed rule ID.");
            if (!seen.Add(ruleId))
                throw new ArgumentException($"Save snapshot contains duplicate {lifetimeName} completed rule '{ruleId}'.");
        }
    }

    private static void ValidateUnlockIds(ImmutableArray<string> unlockIds, string lifetimeName)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unlockId in unlockIds)
        {
            if (string.IsNullOrWhiteSpace(unlockId))
                throw new ArgumentException($"Save snapshot contains an empty {lifetimeName} unlock ID.");
            if (!seen.Add(unlockId))
                throw new ArgumentException($"Save snapshot contains duplicate {lifetimeName} unlock '{unlockId}'.");
        }
    }

    public SnapshotChronicle Capture() => new(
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
                entry.Lifetime,
                entry.Seen))
            .ToImmutableArray(),
        discoveries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        queuedDialogueScenes
            .Select(scene => new SnapshotDialogueScene(scene.EntryId, scene.NodeId, scene.Announced))
            .ToImmutableArray(),
        completedDialogueEntries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        CaptureDialoguePaths()
            .Select(path => new SnapshotDialoguePath(path.EntryId, path.ReplyIds))
            .ToImmutableArray());

    public void Restore(SnapshotChronicle snapshot)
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
        dialoguePaths.Clear();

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
            var entry = new NarrativeEntryState(saved.Id, saved.DefinitionId, saved.Text, saved.Lifetime)
            {
                Seen = saved.Seen
            };
            entries.Add(entry);
        }
        foreach (var discovery in snapshot.Discoveries)
            discoveries.Add(discovery);
        foreach (var scene in snapshot.QueuedDialogueScenes)
            queuedDialogueScenes.Add(new DialogueSceneState(scene.EntryId, scene.NodeId, scene.Announced ?? false));
        foreach (var entry in snapshot.CompletedDialogueEntries)
            completedDialogueEntries.Add(entry);
        foreach (var path in snapshot.DialoguePaths)
            dialoguePaths[path.EntryId] = path.ReplyIds;

        nextEntryId = snapshot.NextEntryId;
    }

    public PermanentChronicle CapturePermanent() => new(
        permanentCompletedRules.Order(StringComparer.Ordinal).ToImmutableArray(),
        permanentUnlocks.Order(StringComparer.Ordinal).ToImmutableArray(),
        nextEntryId,
        entries
            .Where(entry => entry.Lifetime == Lifetime.Permanent)
            .Select(entry => new PermanentNarrativeEntry(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Seen))
            .ToImmutableArray(),
        discoveries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        completedDialogueEntries.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
        CaptureDialoguePaths());

    public void ReplacePermanent(PermanentChronicle permanent)
    {
        ArgumentNullException.ThrowIfNull(permanent);

        permanentCompletedRules.Clear();
        permanentUnlocks.Clear();
        entries.RemoveAll(entry => entry.Lifetime == Lifetime.Permanent);
        discoveries.Clear();
        queuedDialogueScenes.Clear();
        completedDialogueEntries.Clear();
        dialoguePaths.Clear();

        foreach (var ruleId in permanent.CompletedRules)
            permanentCompletedRules.Add(ruleId);
        foreach (var unlockId in permanent.Unlocks)
            permanentUnlocks.Add(unlockId);
        foreach (var saved in permanent.Entries)
        {
            entries.Add(new NarrativeEntryState(saved.Id, saved.DefinitionId, saved.Text, Lifetime.Permanent)
            {
                Seen = saved.Seen
            });
        }
        foreach (var discovery in permanent.Discoveries)
            discoveries.Add(discovery);
        foreach (var entry in permanent.CompletedDialogueEntries)
            completedDialogueEntries.Add(entry);
        foreach (var path in permanent.DialoguePaths)
            dialoguePaths[path.EntryId] = path.ReplyIds;

        nextEntryId = permanent.NextEntryId;
    }

    private HashSet<string> CompletedRules(Lifetime lifetime) => lifetime switch
    {
        Lifetime.Run => runCompletedRules,
        Lifetime.Permanent => permanentCompletedRules,
        _ => throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Unknown lifetime.")
    };

    private HashSet<string> Unlocks(Lifetime lifetime) => lifetime switch
    {
        Lifetime.Run => runUnlocks,
        Lifetime.Permanent => permanentUnlocks,
        _ => throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Unknown lifetime.")
    };
}

internal sealed record DialogueResolution(
    DialogueNodeDefinition Node,
    ImmutableArray<string> SelectedReplyIds,
    bool IsComplete,
    string? TerminalText);
