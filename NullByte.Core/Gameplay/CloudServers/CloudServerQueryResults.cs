using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.CloudServers;

/// <summary>Immutable cloud-server summary, supported tiers, current purchase costs and owned servers.</summary>
public sealed record CloudServersQueryResult(
    int ServerCount,
    int MaximumCount,
    ImmutableArray<int> RamTiers,
    ImmutableArray<decimal?> PurchaseCosts,
    ImmutableArray<CloudServerQueryResult> Servers);

public sealed record CloudServerQueryResult(
    ServerId ServerId,
    string Hostname,
    int RamGb,
    int? NextRamGb,
    decimal? NextUpgradeCost);
