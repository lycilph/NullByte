namespace NullByte.Core.Persistence.Contracts;

/// <summary>
/// Supplies the identity of the content set the running game was built from.
/// Infrastructure implements this port from the authored content; Core never hard-codes it.
/// </summary>
public interface IGameContentIdentityProvider
{
    /// <summary>Returns the active content identity.</summary>
    GameContentIdentity Load();
}
