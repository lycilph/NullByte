namespace NullByte.Domain.Progression;

/// <summary>Installed augmentations are permanent; purchases are queued until the next install.</summary>
public sealed class AugmentationState
{
    private readonly Dictionary<string, int> installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> queued = [];

    public IReadOnlyDictionary<string, int> Installed => new Dictionary<string, int>(installed, StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> Queued => queued.ToArray();
    public int InstallCount { get; private set; }
    public int InstalledCount => installed.Count;
    public int GetInstalledLevel(string augmentationId) => installed.GetValueOrDefault(augmentationId);
    public bool IsInstalled(string augmentationId) => installed.ContainsKey(augmentationId);
    public int GetQueuedCount(string augmentationId) => queued.Count(x => x.Equals(augmentationId, StringComparison.OrdinalIgnoreCase));

    public void Queue(string augmentationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(augmentationId);
        queued.Add(augmentationId);
    }

    public void InstallQueued()
    {
        foreach (var id in queued)
            installed[id] = checked(GetInstalledLevel(id) + 1);
        queued.Clear();
        InstallCount = checked(InstallCount + 1);
    }

    public void RestoreInstalled(IEnumerable<KeyValuePair<string, int>> augmentations, int installCount)
    {
        ArgumentNullException.ThrowIfNull(augmentations);
        ArgumentOutOfRangeException.ThrowIfNegative(installCount);
        if (installed.Count != 0 || queued.Count != 0 || InstallCount != 0)
            throw new InvalidOperationException("Augmentation state can only be restored once.");
        foreach (var (id, level) in augmentations)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
            if (!installed.TryAdd(id, level))
                throw new ArgumentException($"Installed augmentation '{id}' is duplicated.", nameof(augmentations));
        }
        InstallCount = installCount;
    }

    public void RestoreQueued(IEnumerable<string> augmentations)
    {
        ArgumentNullException.ThrowIfNull(augmentations);
        if (queued.Count != 0) throw new InvalidOperationException("Queued augmentations can only be restored once.");
        foreach (var id in augmentations)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            queued.Add(id);
        }
    }
}
