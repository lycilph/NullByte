using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record GameContent
{
    public const string FirstHackEntryId = "entries.first-hack";
    public const string FirstScanEntryId = "entries.first-scan";

    public static GameContent Starter { get; } = new()
    {
        NarrativeEntries =
        [
            new NarrativeEntryDefinition(
                FirstHackEntryId,
                "First successful breach on {TargetHostname}. Something is listening back."),
            new NarrativeEntryDefinition(
                FirstScanEntryId,
                "You have opened the door to a wider world, you can now <connect> to other servers.")
        ]
    };

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    internal void Validate()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in NarrativeEntries)
        {
            if (entry is null)
                throw new ArgumentException("Narrative entries cannot contain null values.", nameof(NarrativeEntries));
            if (string.IsNullOrWhiteSpace(entry.Id))
                throw new ArgumentException("Narrative entry IDs must be non-empty.", nameof(NarrativeEntries));
            if (!ids.Add(entry.Id))
                throw new ArgumentException($"Duplicate narrative entry ID '{entry.Id}'.", nameof(NarrativeEntries));
            if (entry.TextTemplate is null)
                throw new ArgumentException($"Narrative entry '{entry.Id}' requires a text template.", nameof(NarrativeEntries));
        }
    }
}
