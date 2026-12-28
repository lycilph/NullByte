namespace NullByte.ScriptApi;

/// <summary>
/// Faction information exposed through <c>nb.Factions</c>. Read-only:
/// joining, working for a faction and donating are done at the terminal/UI.
/// Names are the catalogue ids (<c>ghostline</c>, …), matched
/// case-insensitively, display names included.
/// </summary>
public interface IScriptFactionsApi
{
    /// <summary>Lists the ids of all factions.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetFactionsAsync();

    /// <summary>Lists the factions that have invited the player and that the player has not joined.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetInvitationsAsync();

    /// <summary>Lists the factions the player has joined.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetJoinedAsync();

    /// <summary>Gets a faction, or null if there is none with that name.</summary>
    [RamCost(0.5)]
    Task<ScriptFactionInfo?> GetInfoAsync(string faction);

    /// <summary>Gets the reputation earned with a faction in this run.</summary>
    [RamCost(0.3)]
    Task<double> GetReputationAsync(string faction);

    /// <summary>Gets the favor kept with a faction from earlier runs.</summary>
    [RamCost(0.3)]
    Task<double> GetFavorAsync(string faction);
}

/// <summary>A faction, as seen by a script. Id is the catalogue id.</summary>
public sealed record ScriptFactionInfo(
    string Id,
    string Description,
    bool Joined,
    bool Invited,
    double Reputation,
    double Favor,
    IReadOnlyList<string> Work,
    IReadOnlyList<string> Enemies);
