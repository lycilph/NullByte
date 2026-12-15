namespace NullByte.Content.Activities;

public sealed record ActivityCompanyDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityCareerDefinition> Careers { get; init; } = [];
}
