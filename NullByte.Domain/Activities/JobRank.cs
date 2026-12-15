using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record JobRank(
    string Title,
    double SalaryPerSecond,
    double ReputationPerSecond,
    double RequiredReputation,
    ImmutableDictionary<SkillKind, int> RequiredLevels,
    ImmutableDictionary<SkillKind, double> ExperiencePerSecond,
    ImmutableDictionary<SkillKind, double> ReputationWeights)
{
    public double ReputationSkillFloor { get; init; }
}
