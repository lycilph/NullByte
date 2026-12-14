namespace NullByte.Domain.Facts;

/// <summary>Describes the player inspecting their initial status.</summary>
public sealed record StatusInspectedFact : IGameFact
{
    public string Id => GameFactIds.StatusInspected;
}
