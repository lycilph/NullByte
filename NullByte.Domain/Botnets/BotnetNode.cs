namespace NullByte.Domain.Botnets;

/// <summary>A single passive-income node in the player's botnet.</summary>
public sealed class BotnetNode
{
    public BotnetNode(int level = 1, int ram = 1, int cores = 1)
    {
        if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
        if (ram < 1 || !int.IsPow2(ram)) throw new ArgumentOutOfRangeException(nameof(ram), "RAM must be a power of two.");
        if (cores < 1) throw new ArgumentOutOfRangeException(nameof(cores));

        Level = level;
        Ram = ram;
        Cores = cores;
    }

    public int Level { get; private set; }
    public int Ram { get; private set; }
    public int Cores { get; private set; }

    internal void ApplyUpgrade(BotnetUpgradeKind kind)
    {
        switch (kind)
        {
            case BotnetUpgradeKind.Level:
                Level = checked(Level + 1);
                break;
            case BotnetUpgradeKind.Ram:
                Ram = checked(Ram * 2);
                break;
            case BotnetUpgradeKind.Cores:
                Cores = checked(Cores + 1);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.");
        }
    }
}
