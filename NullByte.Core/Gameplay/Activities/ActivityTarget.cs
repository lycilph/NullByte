using NullByte.Core.Gameplay.Factions;

namespace NullByte.Core.Gameplay.Activities;

/// <summary>Closed set of kind-specific activity targets.</summary>
public abstract record ActivityTarget
{
    private ActivityTarget()
    {
    }

    public sealed record Study(string CourseId, string FacilityId) : ActivityTarget;

    public sealed record Training(string CourseId, string FacilityId) : ActivityTarget;

    public sealed record FactionWork(string FactionId, FactionWorkKind WorkKind) : ActivityTarget;

    public sealed record CompanyWork(string CompanyId, string CareerId, string RankId) : ActivityTarget;

    public sealed record Crime(string CrimeId) : ActivityTarget;
}
