namespace NullByte.Content.Activities;

public sealed record ActivityCareerContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ActivityRankContentDefinition> Ranks { get; init; } = [];
}
