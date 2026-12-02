namespace NullByte.Content;

/// <summary>
/// Authored progression metadata. Gameplay event identifiers are references to events registered by the game;
/// content can map those events to milestones but cannot introduce executable event handlers.
/// </summary>
public sealed class ProgressionContentDefinition
{
    public List<ProgressionCapabilityDefinition> Capabilities { get; set; } = [];
    public List<ProgressionMilestoneDefinition> Milestones { get; set; } = [];
    public List<ProgressionProgramDefinition> Programs { get; set; } = [];
    public List<ProgressionSystemDefinition> Systems { get; set; } = [];
    public List<ProgressionRelationshipDefinition> Relationships { get; set; } = [];
}

public sealed class ProgressionCapabilityDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class ProgressionMilestoneDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string GameplayEventId { get; set; } = string.Empty;
    public string NarrativeEntryId { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

public sealed class ProgressionProgramDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Price { get; set; }
}

public sealed class ProgressionSystemDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class ProgressionRelationshipDefinition
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public ProgressionRelationshipKind Kind { get; set; }
}

public enum ProgressionRelationshipKind
{
    Grants,
    Requires,
    Unlocks,
    Uses
}
