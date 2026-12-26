using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CourseDefinition(
    string Id,
    string Name,
    FacilityKind Kind,
    decimal CostPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableArray<string> AllowedFacilityIds = default);
