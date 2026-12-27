using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CrimeDefinition(
    string Id,
    string Name,
    string Description,
    TimeSpan Duration,
    decimal MoneyReward,
    double Difficulty,
    ImmutableDictionary<string, double> Experience,
    ImmutableDictionary<string, double> SuccessWeights);
