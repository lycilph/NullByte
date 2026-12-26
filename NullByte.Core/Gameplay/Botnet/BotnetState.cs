using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Botnet;

internal sealed record BotnetNodeState(int Level, int Ram, int Cores);

/// <summary>Run-scoped botnet nodes and lifetime earnings.</summary>
internal sealed class BotnetState : IBotnetStateView
{
    private readonly List<BotnetNodeState> nodes = [];

    public IReadOnlyList<BotnetNodeState> Nodes => nodes;

    public decimal TotalEarned { get; private set; }

    public void AddNode() => nodes.Add(new BotnetNodeState(1, 1, 1));

    public void Upgrade(int index, BotnetUpgradeKind kind)
    {
        var node = nodes[index];
        nodes[index] = kind switch
        {
            BotnetUpgradeKind.Level => node with { Level = checked(node.Level + 1) },
            BotnetUpgradeKind.Ram => node with { Ram = checked(node.Ram * 2) },
            BotnetUpgradeKind.Cores => node with { Cores = checked(node.Cores + 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.")
        };
    }

    public void RecordEarnings(decimal amount) => TotalEarned += amount;

    public SnapshotBotnet Capture() => new(
        nodes.Select(node => new SnapshotBotnetNode(node.Level, node.Ram, node.Cores)).ToImmutableArray(),
        TotalEarned);

    public void Restore(SnapshotBotnet snapshot)
    {
        nodes.Clear();
        nodes.AddRange(snapshot.Nodes.Select(node => new BotnetNodeState(node.Level, node.Ram, node.Cores)));
        TotalEarned = snapshot.TotalEarned;
    }

    public static void ValidateSnapshot(SnapshotBotnet snapshot, BalanceConfig balance)
    {
        if (snapshot is null || snapshot.Nodes.IsDefault)
            throw new ArgumentException("Save is missing botnet state.");
        if (snapshot.TotalEarned < 0m)
            throw new ArgumentException("Botnet earnings cannot be negative.");
        foreach (var node in snapshot.Nodes)
        {
            if (node is null ||
                node.Level < 1 || node.Level > balance.BotnetMaxLevel ||
                node.Ram < 1 || node.Ram > balance.BotnetMaxRam || !int.IsPow2(node.Ram) ||
                node.Cores < 1 || node.Cores > balance.BotnetMaxCores)
            {
                throw new ArgumentException("Save contains an invalid botnet node.");
            }
        }
    }
}
