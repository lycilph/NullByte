namespace NullByte.Core.Persistence.Contracts;

/// <summary>
/// Upgrades a save written for one version of the authored content so that it matches the next
/// version. Without a registered migration, a save whose content version differs from the active
/// one is rejected. Migrations are chained, so each one only needs to know its direct successor.
/// </summary>
public interface IGameSaveMigration
{
    /// <summary>Gets the content set this migration applies to.</summary>
    string ContentId { get; }

    /// <summary>Gets the content version that this migration accepts.</summary>
    string FromVersion { get; }

    /// <summary>Gets the content version of the snapshot this migration returns.</summary>
    string ToVersion { get; }

    /// <summary>
    /// Transforms the snapshot's state. The restorer stamps <see cref="ToVersion"/> on the result,
    /// so implementations only change the data that differs between the two versions.
    /// </summary>
    GameSaveSnapshot Migrate(GameSaveSnapshot snapshot);
}
