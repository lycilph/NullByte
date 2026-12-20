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

    private HashSet<string> CompletedRules(ProgressionScope scope) => scope switch
    {
        ProgressionScope.Run => runCompletedRules,
        ProgressionScope.Permanent => permanentCompletedRules,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown progression scope.")
    };
}
