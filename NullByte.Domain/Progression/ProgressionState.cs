namespace NullByte.Domain.Progression;

/// <summary>Player-specific faction standing. Reputation is run-local; favor survives augmentation installation.</summary>
public sealed class FactionState
{
    private readonly HashSet<string> invited = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> joined = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> favor = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Invited => invited.ToArray();
    public IReadOnlyCollection<string> Joined => joined.ToArray();
    public IReadOnlyDictionary<string, double> Reputation => new Dictionary<string, double>(reputation, StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, double> Favor => new Dictionary<string, double>(favor, StringComparer.OrdinalIgnoreCase);
    public bool IsInvited(string factionId) => invited.Contains(factionId);
    public bool IsJoined(string factionId) => joined.Contains(factionId);
    public double GetReputation(string factionId) => reputation.GetValueOrDefault(factionId);
    public double GetFavor(string factionId) => favor.GetValueOrDefault(factionId);

    public bool Invite(string factionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        return !joined.Contains(factionId) && invited.Add(factionId);
    }

    public bool Join(string factionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!invited.Remove(factionId)) return false;
        return joined.Add(factionId);
    }

    public void Restore(
        IEnumerable<string> invitedFactions,
        IEnumerable<string> joinedFactions,
        IReadOnlyDictionary<string, double> reputationValues,
        IReadOnlyDictionary<string, double> favorValues)
    {
        ArgumentNullException.ThrowIfNull(invitedFactions);
        ArgumentNullException.ThrowIfNull(joinedFactions);
        ArgumentNullException.ThrowIfNull(reputationValues);
        ArgumentNullException.ThrowIfNull(favorValues);
        if (invited.Count != 0 || joined.Count != 0 || reputation.Count != 0 || favor.Count != 0)
            throw new InvalidOperationException("Faction state can only be restored once.");

        foreach (var id in invitedFactions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (!invited.Add(id))
                throw new ArgumentException($"Faction invitation '{id}' is duplicated.", nameof(invitedFactions));
        }
        foreach (var id in joinedFactions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (!joined.Add(id) || invited.Contains(id))
                throw new ArgumentException($"Faction membership '{id}' is duplicated or also invited.", nameof(joinedFactions));
        }
        foreach (var (id, amount) in reputationValues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ValidateAmount(amount, nameof(reputationValues));
            reputation.Add(id, amount);
        }
        foreach (var (id, amount) in favorValues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ValidateAmount(amount, nameof(favorValues));
            favor.Add(id, amount);
        }
    }

    public void AddReputation(string factionId, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        ValidateAmount(amount, nameof(amount));
        reputation[factionId] = GetReputation(factionId) + amount;
    }

    public void AddFavor(string factionId, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        ValidateAmount(amount, nameof(amount));
        favor[factionId] = GetFavor(factionId) + amount;
    }

    /// <summary>Converts current-run reputation into permanent favor and clears run-local faction state.</summary>
    public void ConvertReputationToFavor()
    {
        foreach (var (factionId, amount) in reputation)
            favor[factionId] = GetFavor(factionId) + amount;
        reputation.Clear();
        invited.Clear();
        joined.Clear();
    }

    private static void ValidateAmount(double amount, string parameterName)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(parameterName, "Faction standing must be finite and non-negative.");
    }
}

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
