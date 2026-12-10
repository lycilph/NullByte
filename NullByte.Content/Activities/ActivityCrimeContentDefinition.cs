namespace NullByte.Content.Activities;

public sealed record ActivityCrimeContentDefinition
{
    public string Name { get; init; } = string.Empty;
    public double DurationSeconds { get; init; }
    public decimal Money { get; init; }
    public double Difficulty { get; init; }
    public IReadOnlyDictionary<string, double> Experience { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> SuccessWeights { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
}
