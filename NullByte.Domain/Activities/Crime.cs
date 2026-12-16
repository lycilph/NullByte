using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record Crime(
    string Id,
    double DurationSeconds,
    decimal Reward,
    double Difficulty,
    ImmutableDictionary<SkillKind, double> Experience,
    ImmutableDictionary<SkillKind, double> SuccessWeights);
