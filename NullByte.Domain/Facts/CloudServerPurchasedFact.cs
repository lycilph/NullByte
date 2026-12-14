namespace NullByte.Domain.Facts;

/// <summary>Describes a cloud server purchased and added to the player's network.</summary>
public sealed record CloudServerPurchasedFact(Guid ServerId, string Hostname, double RamGb, decimal Cost) : IGameFact
{
    public string Id => GameFactIds.CloudServerPurchased;
}
