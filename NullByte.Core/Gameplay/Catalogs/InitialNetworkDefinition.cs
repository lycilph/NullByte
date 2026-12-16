namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Core-owned initial world definition, independent of the authored content format.</summary>
public sealed record InitialNetworkDefinition(
    IReadOnlyList<InitialServerDefinition> Servers,
    IReadOnlyList<InitialConnectionDefinition> Connections);

public sealed record InitialServerDefinition(
    string Hostname,
    decimal StartingMoney,
    decimal MaximumMoney,
    double MinimumSecurity,
    double StartingSecurity,
    double RamGb,
    bool HasRootAccess)
{
    public bool IsHomeServer { get; init; }
    public double BaseDifficulty { get; init; }
    public int RequiredHackingLevel { get; init; } = 1;
    public double GrowthParameter { get; init; }
    public IReadOnlyList<string> Ports { get; init; } = [];
    public int RequiredPorts { get; init; }
}

public sealed record InitialConnectionDefinition(string From, string To);
