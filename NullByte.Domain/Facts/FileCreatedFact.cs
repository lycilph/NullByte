namespace NullByte.Domain.Facts;

/// <summary>Describes a new non-directory file created in the virtual file system.</summary>
public sealed record FileCreatedFact(Guid ServerId, string Hostname, string Path, string Filename) : IGameFact
{
    public string Id => GameFactIds.FileCreated;
}
