namespace NullByte.Content.Activities;

public sealed record ActivityCareerDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityRankDefinition> Ranks { get; init; } = [];
}
