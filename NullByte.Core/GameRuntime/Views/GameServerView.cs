using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>Immutable application-facing projection of a server.</summary>
public sealed record GameServerView(
    string Id,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    double RamGb,
    bool HasRootAccess,
    ImmutableArray<string> ConnectedServerIds,
    double BaseDifficulty = 0,
    int RequiredHackingLevel = 1,
    double GrowthParameter = 0,
    bool HasBackdoor = false);
