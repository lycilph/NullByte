namespace NullByte.Core.Content;

public enum FacilityKind
{
    University,
    Gym
}

public sealed record FacilityDefinition(
    string Id,
    string Name,
    FacilityKind Kind,
    double ExperienceMultiplier,
    decimal CostMultiplier);
