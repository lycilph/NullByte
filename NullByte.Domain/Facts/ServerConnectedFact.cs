namespace NullByte.Domain.Facts;

/// <summary>Describes the player connecting to a different server.</summary>
public sealed record ServerConnectedFact(Guid ServerId, string Hostname, string? PreviousHostname) : IGameFact
{
    public string Id => GameFactIds.ServerConnected;
}
