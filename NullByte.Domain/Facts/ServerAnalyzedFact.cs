namespace NullByte.Domain.Facts;

/// <summary>Describes a completed analysis of a discovered server.</summary>
public sealed record ServerAnalyzedFact(Guid ServerId, string Hostname) : IGameFact
{
    public string Id => GameFactIds.ServerAnalyzed;
}
