namespace NullByte.Domain.Facts;

/// <summary>Describes a server becoming newly known to the player.</summary>
public sealed record ServerDiscoveredFact(Guid ServerId, string Hostname, string Source) : IGameFact
{
    public string Id => GameFactIds.ServerDiscovered;
}
