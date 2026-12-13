namespace NullByte.Domain.Facts;

/// <summary>Describes a new non-directory file created in the virtual file system.</summary>
public sealed record FileCreatedFact(Guid ServerId, string Path) : IGameFact
{
    public string Id => GameFactIds.FileCreated;
}
