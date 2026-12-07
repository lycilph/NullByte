namespace NullByte.Core.Persistence;

/// <summary>
/// Describes a save slot without exposing its serialized contents.
/// </summary>
public sealed record GameSaveSlotInfo(
    string Name,
    DateTimeOffset SavedAt,
    TimeSpan? ElapsedGameTime,
    bool IsAutosave)
{
    public DateTimeOffset LocalSavedAt => SavedAt.ToLocalTime();
}
