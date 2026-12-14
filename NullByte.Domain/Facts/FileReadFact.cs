namespace NullByte.Domain.Facts;

/// <summary>Describes a successful player-facing read of a virtual file.</summary>
public sealed record FileReadFact(Guid ServerId, string Hostname, string Path, string Filename) : IGameFact
{
    public string Id => GameFactIds.FileRead;
}
