namespace NullByte.Core.Persistence.Model;

/// <summary>
/// Identifies one authored content set and its version. Saves are bound to this identity
/// because they reference content-defined state (for example server identifiers).
/// </summary>
public sealed record GameContentIdentity
{
    public GameContentIdentity(string id, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        Id = id;
        Version = version;
    }

    public string Id { get; }

    public string Version { get; }
}
