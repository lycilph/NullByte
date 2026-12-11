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

/// <summary>A faction, as seen by a script. Name is the catalogue id.</summary>
public sealed record ScriptFactionInfo(
    string Name,
    string Description,
    bool Joined,
    bool Invited,
    double Reputation,
    double Favor,
    IReadOnlyList<string> Work,
    IReadOnlyList<string> Enemies);

/// <summary>
/// Augmentation information exposed through <c>nb.Augmentations</c>.
/// Read-only: buying and installing augmentations are done at the
/// terminal/UI (installing ends every running script).
/// </summary>
public interface IScriptAugmentationsApi
{
    /// <summary>Lists the ids of all augmentations.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetAugmentationsAsync();

    /// <summary>Lists the ids of the installed augmentations.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetInstalledAsync();

    /// <summary>Lists the augmentations bought in this run, in purchase order. A repeatable one can be listed more than once.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetQueuedAsync();

    /// <summary>Lists the ids of the augmentations a faction sells.</summary>
    [RamCost(0.3)]
    Task<IReadOnlyList<string>> GetOfferedAsync(string faction);

    /// <summary>Gets an augmentation, or null if there is none with that name.</summary>
    [RamCost(0.5)]
    Task<ScriptAugmentationInfo?> GetInfoAsync(string augmentation);

    /// <summary>Gets what an augmentation costs now.</summary>
    [RamCost(0.3)]
    Task<decimal> GetPriceAsync(string augmentation);

    /// <summary>Gets the reputation with the selling faction that an augmentation asks for now.</summary>
    [RamCost(0.3)]
    Task<double> GetReputationRequirementAsync(string augmentation);

    /// <summary>Gets how many times augmentations have been installed.</summary>
    [RamCost(0.1)]
    Task<int> GetInstallCountAsync();
}

/// <summary>An augmentation, as seen by a script. Name is the catalogue id.</summary>
public sealed record ScriptAugmentationInfo(
    string Name,
    string Description,
    IReadOnlyList<string> Factions,
    decimal Price,
    double Reputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<string, double> Effects,
    int InstalledLevel,
    int QueuedCount,
    bool Repeatable);
