namespace NullByte.Content.Activities;

public sealed record ActivityCompanyContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityCareerContentDefinition> Careers { get; init; } = [];
}
