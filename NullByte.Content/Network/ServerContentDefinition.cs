using System.Diagnostics;

namespace NullByte.Content.Network;

[DebuggerDisplay("{Hostname,nq} | RAM={MaximumRam,nq}GB | Home={IsHomeServer}")]
public sealed record ServerContentDefinition
{
    public string Hostname { get; init; } = string.Empty;
    public double MaximumMoney { get; init; }
    public double StartingMoney { get; init; }
    public double BaseDifficulty { get; init; }
    public double MinimumSecurity { get; init; }
    public double StartingSecurity { get; init; }
    public int RequiredHackingLevel { get; init; } = 1;
    public double GrowthParameter { get; init; }
    public double MaximumRam { get; init; }
    public bool HasRootAccess { get; init; }
    public bool IsHomeServer { get; init; }
    public IReadOnlyList<string> Ports { get; init; } = [];
    public int RequiredPorts { get; init; }
}
