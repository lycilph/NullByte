namespace NullByte.Content.Progression;

/// <summary>
/// Groups related capabilities for presentation and derived capability-map views.
/// </summary>
public sealed record SystemDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string?>? CapabilityIds { get; init; } = [];
}
