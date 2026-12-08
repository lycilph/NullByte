namespace NullByte.Core.Gameplay;

/// <summary>Starts a timed analysis of a discovered server; null targets the current server.</summary>
public sealed record AnalyzeCommand(string? Hostname = null) : ICommand<AnalyzeResult>;

public sealed record AnalyzeResult(
    string Hostname,
    bool HasRootAccess,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    double RamGb);
