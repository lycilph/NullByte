namespace NullByte.Domain.Facts;

/// <summary>Describes a completed crime attempt, whether successful or not.</summary>
public sealed record CrimeAttemptResolvedFact(string CrimeId, bool Succeeded, decimal Reward) : IGameFact
{
    public string Id => GameFactIds.CrimeAttemptResolved;
}
