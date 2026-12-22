using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CrimeDefinition(
    string Id,
    string Name,
    string Description,
    TimeSpan Duration,
    double SuccessChance,
    decimal MoneyReward,
    ImmutableDictionary<string, double> SuccessExperience,
    ImmutableDictionary<string, double> FailureExperience);
