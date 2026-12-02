namespace NullByte.Core.Scripting.Progression;

/// <summary>
/// Defines the augmentations sub-API exposed to player-written scripts through <c>nb.Augmentations</c>.
/// </summary>
/// <remarks>
/// It only reads. Buying and installing augmentations are done in the console. Names are the ones the console
/// uses; a script that gets one wrong gets an exception, except where a method says it returns null.
/// </remarks>
public interface INullByteAugmentationsApi
{
    /// <summary>Lists the names of all augmentations.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetAugmentations();

    /// <summary>Lists the names of the installed augmentations.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetInstalled();

    /// <summary>Lists the augmentations bought in this run, in the order they were bought. A repeatable one can be listed more than once.</summary>
    [RamCost(0.2)]
    IReadOnlyList<string> GetQueued();

    /// <summary>Lists the names of the augmentations a faction sells.</summary>
    [RamCost(0.3)]
    IReadOnlyList<string> GetOffered(string faction);

    /// <summary>Gets an augmentation, or null if there is none with that name.</summary>
    [RamCost(0.5)]
    AugmentationInfo? GetInfo(string augmentation);

    /// <summary>Gets what an augmentation costs now.</summary>
    [RamCost(0.3)]
    double GetPrice(string augmentation);

    /// <summary>Gets the reputation with the selling faction that an augmentation asks for now.</summary>
    [RamCost(0.3)]
    double GetReputationRequirement(string augmentation);

    /// <summary>Gets how many times augmentations have been installed.</summary>
    [RamCost(0.1)]
    int GetInstallCount();
}
