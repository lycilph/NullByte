using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record StudyCourseDefinition(
    string Id,
    string Name,
    decimal CostPerSecond,
    double HackingExperiencePerSecond,
    ImmutableArray<string> AllowedFacilityIds = default);
