using NullByte.Content;

namespace NullByte.Core.Narrative;

/// <summary>Runtime lookup for authored gameplay-event to milestone and capability mappings.</summary>
public sealed class ProgressionRuntimeCatalog
{
    private readonly IReadOnlyDictionary<string, ProgressionRuntimeMilestone> milestonesByEvent;

    public ProgressionRuntimeCatalog(
        ProgressionContentDefinition definition,
        IEnumerable<NarrativeEntry> narrativeEntries)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(narrativeEntries);
        ProgressionContentValidator.Validate(definition);

        var entriesById = narrativeEntries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        var grantsByMilestone = definition.Relationships
            .Where(relationship => relationship.Kind == ProgressionRelationshipKind.Grants)
            .GroupBy(relationship => relationship.From, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(relationship => relationship.To).ToArray(),
                StringComparer.Ordinal);

        var byEvent = new Dictionary<string, ProgressionRuntimeMilestone>(StringComparer.Ordinal);
        foreach (var milestone in definition.Milestones)
        {
            if (!entriesById.TryGetValue(milestone.NarrativeEntryId, out var entry))
                throw new InvalidDataException(
                    $"Progression milestone '{milestone.Id}' references unknown narrative entry '{milestone.NarrativeEntryId}'.");

            if (!string.Equals(entry.MilestoneId, milestone.Id, StringComparison.Ordinal))
                throw new InvalidDataException(
                    $"Progression milestone '{milestone.Id}' does not match narrative entry '{milestone.NarrativeEntryId}'.");

            IReadOnlyList<string> grantedCapabilities = grantsByMilestone.TryGetValue(milestone.Id, out var grants)
                ? grants
                : Array.Empty<string>();

            if (!byEvent.TryAdd(
                    milestone.GameplayEventId,
                    new ProgressionRuntimeMilestone(milestone.Id, entry, grantedCapabilities)))
                throw new InvalidDataException(
                    $"Gameplay event '{milestone.GameplayEventId}' is mapped to more than one progression milestone.");
        }

        milestonesByEvent = byEvent;
    }

    public ProgressionRuntimeMilestone GetRequiredForEvent(string gameplayEventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameplayEventId);
        return milestonesByEvent.TryGetValue(gameplayEventId, out var milestone)
            ? milestone
            : throw new KeyNotFoundException($"No progression milestone is registered for gameplay event '{gameplayEventId}'.");
    }
}

public sealed record ProgressionRuntimeMilestone(
    string Id,
    NarrativeEntry Entry,
    IReadOnlyList<string> GrantedCapabilities);
