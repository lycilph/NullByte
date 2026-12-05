namespace NullByte.Core.Persistence;

/// <summary>
/// Raised when a save was created with a different authored content identity.
/// </summary>
public sealed class GameSaveCompatibilityException : InvalidOperationException
{
    public GameSaveCompatibilityException(
        string savedContentId,
        string savedContentVersion,
        string currentContentId,
        string currentContentVersion)
        : base(
            $"The save requires content '{savedContentId}' version '{savedContentVersion}', " +
            $"but the active session uses '{currentContentId}' version '{currentContentVersion}'.")
    {
        SavedContentId = savedContentId;
        SavedContentVersion = savedContentVersion;
        CurrentContentId = currentContentId;
        CurrentContentVersion = currentContentVersion;
    }

    public string SavedContentId { get; }

    public string SavedContentVersion { get; }

    public string CurrentContentId { get; }

    public string CurrentContentVersion { get; }
}
