using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

internal sealed class AugmentationState
{
    private readonly Dictionary<string, int> installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> queued = [];

    public int InstallCount { get; private set; }

    public int InstalledCount => installed.Count;

    public ImmutableArray<string> Queued => [.. queued];

    public IReadOnlyDictionary<string, int> Installed => installed;

    public int GetInstalledLevel(string augmentationId) => installed.GetValueOrDefault(augmentationId);

    public bool IsInstalled(string augmentationId) => installed.ContainsKey(augmentationId);

    public int GetQueuedCount(string augmentationId) =>
        queued.Count(id => string.Equals(id, augmentationId, StringComparison.OrdinalIgnoreCase));

    public void Queue(string augmentationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(augmentationId);
        queued.Add(augmentationId);
    }

    public SnapshotAugmentations Capture() => new(
        installed
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new SnapshotInstalledAugmentation(pair.Key, pair.Value))
            .ToImmutableArray(),
        [.. queued],
        InstallCount);

    public void Restore(SnapshotAugmentations snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        installed.Clear();
        queued.Clear();
        foreach (var entry in snapshot.Installed)
            installed[entry.Id] = entry.Level;
        queued.AddRange(snapshot.Queued);
        InstallCount = snapshot.InstallCount;
    }

    public void RestoreInstalled(ImmutableDictionary<string, int> levels, int installCount)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentOutOfRangeException.ThrowIfNegative(installCount);

        installed.Clear();
        queued.Clear();
        foreach (var pair in levels)
        {
            if (pair.Value <= 0)
                continue;
            installed[pair.Key] = pair.Value;
        }
        InstallCount = installCount;
    }
}
