namespace NullByte.Domain.Facts;

/// <summary>Describes a successful player-initiated read of a virtual file.</summary>
public sealed record FileReadFact(Guid ServerId, string Path) : IGameFact
{
    public string Id => GameFactIds.FileRead;
}
