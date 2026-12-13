using NullByte.Domain.Activities;

namespace NullByte.Domain.Facts;

/// <summary>Describes a player successfully starting an authored activity.</summary>
public sealed record ActivityStartedFact(
    ActivityKind Kind,
    string DefinitionId,
    string? FacilityId,
    string? CompanyId,
    string? CareerId) : IGameFact
{
    public string Id => GameFactIds.ActivityStarted;
}
