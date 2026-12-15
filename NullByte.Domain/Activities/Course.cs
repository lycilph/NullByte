using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record Course(
    string Id,
    ActivityKind Kind,
    decimal CostPerSecond,
    ImmutableDictionary<SkillKind, double> ExperiencePerSecond,
    ImmutableArray<string> AllowedFacilityIds = default);
