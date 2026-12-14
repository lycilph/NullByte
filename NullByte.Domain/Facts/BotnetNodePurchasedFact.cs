namespace NullByte.Domain.Facts;

/// <summary>Describes a successfully purchased botnet node.</summary>
public sealed record BotnetNodePurchasedFact(int NodeIndex, decimal Cost) : IGameFact
{
    public string Id => GameFactIds.BotnetNodePurchased;
    public int Node => NodeIndex;
}
