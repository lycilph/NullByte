namespace NullByte.Core.Content;

public sealed record FacilityDefinition(
    string Id,
    string Name,
    double ExperienceMultiplier,
    decimal CostMultiplier);
