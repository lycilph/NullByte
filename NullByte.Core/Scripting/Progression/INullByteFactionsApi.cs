namespace NullByte.Core.Scripting.Progression;

/// <summary>
/// Defines the factions sub-API exposed to player-written scripts through <c>nb.Factions</c>.
/// </summary>
/// <remarks>
/// It only reads. Joining, working for a faction and donating are done in the console, and installing
/// augmentations is too: it ends every script. Names are the ones the console uses; a script that gets
/// one wrong gets an exception, except where a method says it returns null.
/// </remarks>
public interface INullByteFactionsApi
{
    /// <summary>Lists the names of all factions.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetFactions();

    /// <summary>Lists the factions that have invited the player and that the player has not joined.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetInvitations();

    /// <summary>Lists the factions the player has joined.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetJoined();

    /// <summary>Gets a faction, or null if there is none with that name.</summary>
    [RamCost(0.5)]
    FactionInfo? GetInfo(string faction);

    /// <summary>Gets the reputation earned with a faction in this run.</summary>
    [RamCost(0.3)]
    double GetReputation(string faction);

    /// <summary>Gets the favor kept with a faction from earlier runs.</summary>
    [RamCost(0.3)]
    double GetFavor(string faction);
}
