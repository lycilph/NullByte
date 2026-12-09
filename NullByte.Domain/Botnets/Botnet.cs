namespace NullByte.Domain.Botnets;

/// <summary>The player's botnet and its accumulated passive earnings.</summary>
public sealed class Botnet
{
    private readonly List<BotnetNode> nodes = [];

    public IReadOnlyList<BotnetNode> Nodes => nodes.AsReadOnly();
    public int NodeCount => nodes.Count;
    public double TotalEarned { get; private set; }

    public BotnetNode AddNode()
    {
        var node = new BotnetNode();
        nodes.Add(node);
        return node;
    }

    public bool UpgradeNode(int nodeIndex, BotnetUpgradeKind kind)
    {
        if (nodeIndex < 0 || nodeIndex >= nodes.Count)
            return false;

        nodes[nodeIndex].ApplyUpgrade(kind);
        return true;
    }

    public void RecordEarnings(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Earnings must be finite and non-negative.");

        var total = TotalEarned + amount;
        if (!double.IsFinite(total))
            throw new OverflowException("Botnet lifetime earnings exceeded the supported range.");

        TotalEarned = total;
    }

    public void Restore(IEnumerable<BotnetNode> restoredNodes, double totalEarned)
    {
        ArgumentNullException.ThrowIfNull(restoredNodes);
        if (nodes.Count != 0 || TotalEarned != 0)
            throw new InvalidOperationException("Only an empty botnet can be restored.");
        if (!double.IsFinite(totalEarned) || totalEarned < 0)
            throw new ArgumentOutOfRangeException(nameof(totalEarned));

        var materialized = restoredNodes.ToArray();
        if (materialized.Any(node => node is null))
            throw new ArgumentException("Restored botnet nodes cannot contain null entries.", nameof(restoredNodes));

        nodes.AddRange(materialized);
        TotalEarned = totalEarned;
    }
}
