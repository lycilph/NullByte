namespace NullByte.Content;

/// <summary>Validates stable progression IDs and the typed links between progression nodes.</summary>
public static class ProgressionContentValidator
{
    public static void Validate(ProgressionContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var nodeKinds = new Dictionary<string, string>(StringComparer.Ordinal);
        Register(definition.Capabilities, "capability", nodeKinds);
        Register(definition.Milestones, "milestone", nodeKinds);
        Register(definition.Programs, "program", nodeKinds);
        Register(definition.Systems, "system", nodeKinds);

        foreach (var milestone in definition.Milestones)
        {
            RequireText(milestone.GameplayEventId, $"Gameplay event for milestone '{milestone.Id}'");
            RequireText(milestone.NarrativeEntryId, $"Narrative entry for milestone '{milestone.Id}'");
        }

        foreach (var program in definition.Programs)
        {
            if (!double.IsFinite(program.Price) || program.Price < 0)
                throw new InvalidDataException($"Program '{program.Id}' must have a finite, non-negative price.");
        }

        var relationships = new HashSet<(string From, string To, ProgressionRelationshipKind Kind)>();
        foreach (var relationship in definition.Relationships)
        {
            RequireText(relationship.From, "Progression relationship source");
            RequireText(relationship.To, "Progression relationship target");

            if (!relationships.Add((relationship.From, relationship.To, relationship.Kind)))
                throw new InvalidDataException($"Duplicate progression relationship '{relationship.From}' -> '{relationship.To}' ({relationship.Kind}).");

            if (!nodeKinds.TryGetValue(relationship.From, out var fromKind))
                throw new InvalidDataException($"Progression relationship references unknown source '{relationship.From}'.");
            if (!nodeKinds.TryGetValue(relationship.To, out var toKind))
                throw new InvalidDataException($"Progression relationship references unknown target '{relationship.To}'.");

            var valid = relationship.Kind switch
            {
                ProgressionRelationshipKind.Grants => fromKind == "milestone" && toKind == "capability",
                ProgressionRelationshipKind.Requires => fromKind == "capability" && toKind is "program" or "system",
                ProgressionRelationshipKind.Unlocks => fromKind == "program" && toKind == "system",
                ProgressionRelationshipKind.Uses => fromKind == "capability" && toKind == "system",
                _ => false
            };

            if (!valid)
                throw new InvalidDataException(
                    $"Invalid {relationship.Kind} relationship from {fromKind} '{relationship.From}' to {toKind} '{relationship.To}'.");
        }
    }

    private static void Register<T>(IEnumerable<T> definitions, string kind, IDictionary<string, string> nodeKinds)
        where T : class
    {
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            var id = definition switch
            {
                ProgressionCapabilityDefinition capability => capability.Id,
                ProgressionMilestoneDefinition milestone => milestone.Id,
                ProgressionProgramDefinition program => program.Id,
                ProgressionSystemDefinition system => system.Id,
                _ => throw new ArgumentOutOfRangeException(nameof(definitions))
            };

            RequireText(id, $"Progression {kind} ID");
            if (!nodeKinds.TryAdd(id, kind))
                throw new InvalidDataException($"Duplicate progression node ID '{id}'.");
        }
    }

    private static void RequireText(string value, string description)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException($"{description} cannot be empty.");
    }
}
