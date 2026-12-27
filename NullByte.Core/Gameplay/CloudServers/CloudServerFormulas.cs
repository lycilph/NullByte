using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.CloudServers;

/// <summary>Pure cloud-server tier, pricing and definition rules.</summary>
internal static class CloudServerFormulas
{
    public static ImmutableArray<int> RamTiers { get; } = [8, 16, 32, 64, 128, 256];

    public static bool IsSupportedRam(int ramGb) => TryGetTierIndex(ramGb, out _);

    public static bool TryGetTierIndex(int ramGb, out int index)
    {
        index = RamTiers.IndexOf(ramGb);
        return index >= 0;
    }

    public static bool TryGetTierIndex(double ramGb, out int index)
    {
        for (var candidate = 0; candidate < RamTiers.Length; candidate++)
        {
            if (RamTiers[candidate] == ramGb)
            {
                index = candidate;
                return true;
            }
        }

        index = -1;
        return false;
    }

    public static int? GetNextRamGb(double currentRamGb) =>
        TryGetTierIndex(currentRamGb, out var index) && index + 1 < RamTiers.Length
            ? RamTiers[index + 1]
            : null;

    /// <summary>
    /// Purchase cost is the base cost grown by the existing cloud-server count plus every
    /// intermediate RAM-upgrade step up to the requested tier.
    /// </summary>
    public static bool TryCalculatePurchaseCost(
        int existingCloudServers,
        int ramGb,
        BalanceConfig balance,
        out decimal cost)
    {
        ArgumentNullException.ThrowIfNull(balance);
        cost = 0m;
        if (existingCloudServers < 0 || !TryGetTierIndex(ramGb, out var tierIndex))
            return false;

        var total = balance.CloudServerBaseCost * Math.Pow(balance.CloudServerCostGrowth, existingCloudServers);
        for (var step = 0; step < tierIndex; step++)
            total += RamUpgradeCost(step, balance);
        return TryConvertCost(total, out cost);
    }

    /// <summary>Next-tier upgrade cost for the tier at <paramref name="ramGb"/>, or unavailable when maxed/unrepresentable.</summary>
    public static decimal? CalculateNextUpgradeCost(int ramGb, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (!TryGetTierIndex(ramGb, out var tierIndex) || tierIndex + 1 >= RamTiers.Length)
            return null;

        var total = RamUpgradeCost(tierIndex, balance);
        return TryConvertCost(total, out var cost) ? cost : null;
    }

    private static double RamUpgradeCost(int tierIndex, BalanceConfig balance) =>
        balance.CloudServerRamUpgradeBaseCost * Math.Pow(balance.CloudServerRamUpgradeCostGrowth, tierIndex);

    public static ServerDefinition CreateDefinition(ServerId serverId, string hostname, int ramGb)
    {
        if (!IsSupportedRam(ramGb))
            throw new ArgumentOutOfRangeException(nameof(ramGb), ramGb, "Unsupported cloud-server RAM tier.");
        return new ServerDefinition(
            serverId,
            hostname,
            0m,
            0m,
            1d,
            1d,
            1d,
            1,
            0d,
            ramGb,
            [],
            0,
            StartingRootAccess: true);
    }

    private static bool TryConvertCost(double value, out decimal cost)
    {
        cost = 0m;
        if (!double.IsFinite(value) || value < 0d)
            return false;

        try
        {
            cost = (decimal)value;
            return cost >= 0m;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
