using System.Diagnostics;

namespace NullByte.Core.Domain.Progression;

/// <summary>
/// The augmentations the player has: those installed, which last, and those bought in this run
/// and waiting to be installed.
/// </summary>
/// <remarks>
/// A repeatable augmentation is installed at a level: the number of times it was bought.
/// Only <c>AugmentationService</c> and the prestige code change it. Names are matched ignoring case.
/// </remarks>
[DebuggerDisplay("Installed: {installed.Count}, Queued: {queued.Count}, Installs: {InstallCount}")]
public sealed class AugmentationState
{
    private readonly Dictionary<string, int> installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> queued = [];

    /// <summary>The installed augmentations with their levels (1 unless the augmentation is repeatable).</summary>
    public IReadOnlyDictionary<string, int> Installed => installed;

    /// <summary>The augmentations bought in this run, in the order they were bought. A repeatable one can be there more than once.</summary>
    public IReadOnlyList<string> Queued => queued;

    /// <summary>How many times augmentations have been installed.</summary>
    public int InstallCount { get; internal set; }

    public int GetInstalledLevel(string augmentation) => installed.GetValueOrDefault(augmentation);

    public bool IsInstalled(string augmentation) => installed.ContainsKey(augmentation);

    public int GetQueuedCount(string augmentation)
        => queued.Count(name => string.Equals(name, augmentation, StringComparison.OrdinalIgnoreCase));

    /// <summary>The number of different augmentations installed.</summary>
    public int InstalledCount => installed.Count;

    internal void Queue(string augmentation) => queued.Add(augmentation);

    internal void SetInstalled(string augmentation, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);

        installed[augmentation] = level;
    }

    internal void RestoreQueued(IEnumerable<string> augmentations)
    {
        queued.Clear();
        queued.AddRange(augmentations);
    }

    internal void ClearQueue() => queued.Clear();
}
