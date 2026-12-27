using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

internal sealed class AugmentationState : IAugmentationStateView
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

    internal static void ValidateSnapshot(SnapshotAugmentations? augmentations, SnapshotValidationContext context)
    {
        if (augmentations is null)
            throw new ArgumentException("Save snapshot is missing augmentation state.");
        if (augmentations.Installed.IsDefault || augmentations.Queued.IsDefault)
            throw new ArgumentException("Save snapshot is missing augmentation collections.");
        if (augmentations.InstallCount < 0)
            throw new ArgumentException("Save snapshot augmentation install count cannot be negative.");

        var definitions = context.Content.Augmentations.ToDictionary(
            augmentation => augmentation.Id,
            StringComparer.OrdinalIgnoreCase);
        var installedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var installedLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var installed in augmentations.Installed)
        {
            if (installed is null)
                throw new ArgumentException("Save snapshot contains a null installed augmentation.");
            if (string.IsNullOrWhiteSpace(installed.Id))
                throw new ArgumentException("Save snapshot installed augmentations require an ID.");
            if (!definitions.TryGetValue(installed.Id, out var definition))
                throw new ArgumentException($"Save snapshot references unknown augmentation '{installed.Id}'.");
            if (!installedIds.Add(installed.Id))
                throw new ArgumentException($"Save snapshot contains duplicate installed augmentation '{installed.Id}'.");
            if (installed.Level < 1)
                throw new ArgumentException($"Saved augmentation '{definition.Id}' level must be positive.");
            if (!definition.Repeatable && installed.Level != 1)
                throw new ArgumentException($"Saved non-repeatable augmentation '{definition.Id}' has an invalid level.");
            installedLevels[installed.Id] = installed.Level;
        }

        var queuedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var queuedId in augmentations.Queued)
        {
            if (string.IsNullOrWhiteSpace(queuedId))
                throw new ArgumentException("Save snapshot queued augmentations require an ID.");
            if (!definitions.ContainsKey(queuedId))
                throw new ArgumentException($"Save snapshot references unknown queued augmentation '{queuedId}'.");
            queuedCounts[queuedId] = queuedCounts.GetValueOrDefault(queuedId) + 1;
        }

        foreach (var (id, definition) in definitions)
        {
            if (definition.Repeatable)
                continue;

            var ownedCount = installedLevels.GetValueOrDefault(id) + queuedCounts.GetValueOrDefault(id);
            if (ownedCount > 1)
                throw new ArgumentException($"Saved non-repeatable augmentation '{definition.Id}' is owned more than once.");
        }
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

    public void ReplacePermanent(ImmutableDictionary<string, int> levels, int installCount)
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
