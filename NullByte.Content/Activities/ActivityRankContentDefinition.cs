namespace NullByte.Content.Activities;

public sealed record ActivityRankContentDefinition
{
    public string Title { get; init; } = string.Empty;
    public double SalaryPerSecond { get; init; }
    public double ReputationPerSecond { get; init; }
    public double RequiredReputation { get; init; }
    public IReadOnlyDictionary<string, int> RequiredLevels { get; init; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> ExperiencePerSecond { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> ReputationWeights { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public double ReputationSkillFloor { get; init; }
}
