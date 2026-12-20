using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal sealed class ProgressionState
{
    private readonly List<NarrativeEntryState> entries = [];
    private readonly HashSet<string> permanentCompletedRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> runCompletedRules = new(StringComparer.Ordinal);
    private long nextEntryId = 1;

    public IReadOnlyList<NarrativeEntryState> Entries => entries;

    public bool IsCompleted(ProgressionScope scope, string ruleId) =>
        CompletedRules(scope).Contains(ruleId);

    public void Complete(ProgressionScope scope, string ruleId) => CompletedRules(scope).Add(ruleId);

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
        entries.Clear();

        foreach (var ruleId in snapshot.PermanentCompletedRules)
            permanentCompletedRules.Add(ruleId);
        foreach (var ruleId in snapshot.RunCompletedRules)
            runCompletedRules.Add(ruleId);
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

    private HashSet<string> CompletedRules(ProgressionScope scope) => scope switch
    {
        ProgressionScope.Run => runCompletedRules,
        ProgressionScope.Permanent => permanentCompletedRules,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown progression scope.")
    };
}
