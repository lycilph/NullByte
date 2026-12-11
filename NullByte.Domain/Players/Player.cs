using System.Diagnostics;
using NullByte.Domain.Networking;

namespace NullByte.Domain.Players;

[DebuggerDisplay("$={Money,nq} | Current={CurrentServerId} | Discovered={discoveredServerIds.Count}")]
public sealed class Player
{
    private readonly HashSet<ServerId> discoveredServerIds = [];
    private readonly HashSet<string> ownedProgramIds = new(StringComparer.OrdinalIgnoreCase);

    public Player(decimal money) : this(money, null) { }

    public Player(decimal money, ServerId? homeServerId)
    {
        if (money < 0)
            throw new ArgumentOutOfRangeException(nameof(money), "Money cannot be negative.");
        Money = money;
        HomeServerId = homeServerId;
        CurrentServerId = homeServerId;
        if (homeServerId is { } home) discoveredServerIds.Add(home);
    }

    public ServerId? HomeServerId { get; }
    public ServerId? CurrentServerId { get; private set; }
    public string CurrentDirectory { get; private set; } = "";
    public IReadOnlyCollection<ServerId> DiscoveredServerIds => discoveredServerIds.ToArray();
    public IReadOnlyCollection<string> OwnedProgramIds => ownedProgramIds.ToArray();
    public int DiscoveredServerCount => discoveredServerIds.Count;
    public PlayerSkills Skills { get; } = new();

    public bool HasDiscoveredServer(ServerId serverId) => discoveredServerIds.Contains(serverId);

    public bool DiscoverServer(ServerId serverId)
    {
        if (serverId.Value == Guid.Empty)
            throw new ArgumentException("A server ID cannot be empty.", nameof(serverId));
        return discoveredServerIds.Add(serverId);
    }

    public bool OwnsProgram(string programId) =>
        !string.IsNullOrWhiteSpace(programId) && ownedProgramIds.Contains(programId);

    public bool AddProgram(string programId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programId);
        return ownedProgramIds.Add(programId);
    }

    public void RestorePrograms(IEnumerable<string> programIds)
    {
        ArgumentNullException.ThrowIfNull(programIds);
        foreach (var programId in programIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(programId);
            if (!ownedProgramIds.Add(programId))
                throw new InvalidOperationException($"Program '{programId}' is duplicated.");
        }
    }

    public void ConnectToServer(ServerId serverId)
    {
        if (!discoveredServerIds.Contains(serverId))
            throw new InvalidOperationException($"Server '{serverId}' has not been discovered.");
        if (CurrentServerId != serverId) CurrentDirectory = "";
        CurrentServerId = serverId;
    }

    public void ReturnHome()
    {
        if (HomeServerId is not { } homeServerId)
            throw new InvalidOperationException("The player does not have a home server.");
        if (CurrentServerId != homeServerId) CurrentDirectory = "";
        CurrentServerId = homeServerId;
    }

    internal void ChangeDirectory(string directory) => CurrentDirectory = directory ?? throw new ArgumentNullException(nameof(directory));
    internal void ResetDirectory() => CurrentDirectory = "";

    public decimal Money { get; private set; }

    public void AddMoney(decimal amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        Money += amount;
    }

    public bool TrySubtractMoney(decimal amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (Money < amount) return false;
        Money -= amount;
        return true;
    }
}
