using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Starts a timed analysis of a discovered server; null targets the current server.</summary>
public sealed record AnalyzeCommand(string? Hostname = null) : ICommand<AnalyzeResult>;

public sealed record AnalyzeResult(
    string Hostname,
    bool HasRootAccess,
    bool HasBackdoor,
    int RequiredPorts,
    IReadOnlyList<AnalyzePortStatus> Ports,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    double RamGb);

public sealed record AnalyzePortStatus(ServerPort Port, bool IsOpen);
