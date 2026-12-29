using System.Diagnostics;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

/// <summary>Immutable cloud-server summary, supported tiers, current purchase costs and owned servers.</summary>
public sealed record CloudServersView(
    int ServerCount,
    int MaximumCount,
    ImmutableArray<int> RamTiers,
    ImmutableArray<decimal?> PurchaseCosts,
    ImmutableArray<CloudServerView> Servers);

[DebuggerDisplay("{Hostname}, RAM = {RamGb} GB")]
public sealed record CloudServerView(
    ServerId ServerId,
    string Hostname,
    int RamGb,
    int? NextRamGb,
    decimal? NextUpgradeCost);
