using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record Facility(
    string Id,
    ActivityKind Kind,
    double ExperienceMultiplier,
    decimal CostMultiplier);
