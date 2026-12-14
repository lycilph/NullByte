namespace NullByte.Domain.Facts;

/// <summary>Describes the player gaining root access to a server.</summary>
public sealed record RootAccessGainedFact(Guid ServerId, string Hostname) : IGameFact
{
    public string Id => GameFactIds.RootAccessGained;
}
