namespace NullByte.Core.Persistence.Restoration;

/// <summary>
/// Indicates that a save snapshot cannot be reconstructed into a valid game state.
/// </summary>
public sealed class GameSaveRestoreException : Exception
{
    public GameSaveRestoreException(string message)
        : base(message)
    {
    }

    public GameSaveRestoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
