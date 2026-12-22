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
    private long nextEntryId = 1;

    public IReadOnlyList<NarrativeEntryState> Entries => entries;

    public ImmutableArray<string> EffectiveUnlocks =>
        permanentUnlocks
            .Concat(runUnlocks)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();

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
            .ToImmutableArray());

    public void Restore(SnapshotProgression snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        permanentCompletedRules.Clear();
        runCompletedRules.Clear();
        permanentUnlocks.Clear();
        runUnlocks.Clear();
        entries.Clear();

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
            .ToImmutableArray());

    public void ReplacePermanent(PermanentProgression permanent)
    {
        ArgumentNullException.ThrowIfNull(permanent);

        permanentCompletedRules.Clear();
        permanentUnlocks.Clear();
        entries.RemoveAll(entry => entry.Scope == ProgressionScope.Permanent);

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
