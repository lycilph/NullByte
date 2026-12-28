namespace NullByte.ScriptApi;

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

/// <summary>An augmentation, as seen by a script. Id is the catalogue id.</summary>
public sealed record ScriptAugmentationInfo(
    string Id,
    string Description,
    IReadOnlyList<string> Factions,
    decimal Price,
    double Reputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<string, double> Effects,
    int InstalledLevel,
    int QueuedCount,
    bool Repeatable);
