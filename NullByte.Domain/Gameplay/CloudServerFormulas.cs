namespace NullByte.Domain.Gameplay;

/// <summary>Calculates legacy-compatible cloud-server purchase and RAM-upgrade costs.</summary>
public sealed class CloudServerFormulas
{
    private static readonly int[] RamTierValues = [8, 16, 32, 64, 128, 256];

    public static IReadOnlyList<int> RamTiers { get; } = Array.AsReadOnly(RamTierValues);

    private readonly BalanceConfig balance;

    public CloudServerFormulas(BalanceConfig balance)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));

        if (balance.CloudServerMaxCount < 0)
            throw new ArgumentOutOfRangeException(nameof(balance.CloudServerMaxCount));
        ValidateCost(balance.CloudServerBaseCost, nameof(balance.CloudServerBaseCost));
        ValidateGrowth(balance.CloudServerCostGrowth, nameof(balance.CloudServerCostGrowth));
        ValidateCost(balance.CloudServerRamUpgradeBaseCost, nameof(balance.CloudServerRamUpgradeBaseCost));
        ValidateGrowth(balance.CloudServerRamUpgradeCostGrowth, nameof(balance.CloudServerRamUpgradeCostGrowth));
    }

    public int MaximumCount => balance.CloudServerMaxCount;

    public double CalculateServerCost(int existingCloudServerCount)
    {
        if (existingCloudServerCount < 0) throw new ArgumentOutOfRangeException(nameof(existingCloudServerCount));
        return balance.CloudServerBaseCost * Math.Pow(balance.CloudServerCostGrowth, existingCloudServerCount);
    }

    /// <summary>Combined cost of buying a server at the requested tier (base server plus intermediate RAM upgrades from 8 GB).</summary>
    public double CalculateServerCost(int existingCloudServerCount, int ramGb)
    {
        ValidateRam(ramGb);
        var cost = CalculateServerCost(existingCloudServerCount);
        if (ramGb > RamTierValues[0])
            cost += CalculateRamUpgradeCost(RamTierValues[0], ramGb);
        return cost;
    }

    /// <summary>Calculates the combined cost of moving between two supported RAM tiers.</summary>
    public double CalculateRamUpgradeCost(int currentRamGb, int newRamGb)
    {
        var currentIndex = GetRamTierIndex(currentRamGb, nameof(currentRamGb));
        var newIndex = GetRamTierIndex(newRamGb, nameof(newRamGb));

        if (newIndex <= currentIndex)
            throw new ArgumentOutOfRangeException(nameof(newRamGb), "New RAM must be a higher supported tier.");

        var total = 0.0;
        for (var tierIndex = currentIndex; tierIndex < newIndex; tierIndex++)
            total += balance.CloudServerRamUpgradeBaseCost
                * Math.Pow(balance.CloudServerRamUpgradeCostGrowth, tierIndex);

        return total;
    }

    public static bool IsSupportedRam(int ramGb) => RamTierValues.Contains(ramGb);

    public static bool TryGetNextTier(int currentRamGb, out int nextRamGb)
    {
        var index = Array.IndexOf(RamTierValues, currentRamGb);
        if (index < 0 || index + 1 >= RamTierValues.Length)
        {
            nextRamGb = 0;
            return false;
        }

        nextRamGb = RamTierValues[index + 1];
        return true;
    }

    private static void ValidateRam(int ramGb)
    {
        if (!IsSupportedRam(ramGb))
            throw new ArgumentOutOfRangeException(nameof(ramGb), ramGb, "RAM must be one of the supported cloud-server tiers.");
    }

    private static int GetRamTierIndex(int ramGb, string paramName)
    {
        var index = Array.IndexOf(RamTierValues, ramGb);
        if (index < 0)
            throw new ArgumentOutOfRangeException(paramName, ramGb, "RAM must be one of the supported cloud-server tiers.");
        return index;
    }

    private static void ValidateCost(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name, "Cost must be finite and non-negative.");
    }

    private static void ValidateGrowth(double value, string name)
    {
        if (!double.IsFinite(value) || value < 1)
            throw new ArgumentOutOfRangeException(name, "Cost growth must be finite and at least one.");
    }
}
