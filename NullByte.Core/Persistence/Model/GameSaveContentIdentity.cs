namespace NullByte.Core.Persistence.Model;

/// <summary>
/// Identity of the currently shipped game content. Update the version when authored
/// content changes in a way that makes existing saves incompatible.
/// </summary>
public static class GameSaveContentIdentity
{
    public const string Id = "nullbyte.default";
    public const string Version = "1.0.0";
}
