using NullByte.Core.Content;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

internal static class AugmentationFormulas
{
    public static decimal CalculatePrice(
        AugmentationDefinition definition,
        int queuedCount,
        int ownedLevels,
        BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(balance);
        if (queuedCount < 0)
            throw new ArgumentOutOfRangeException(nameof(queuedCount));
        if (ownedLevels < 0)
            throw new ArgumentOutOfRangeException(nameof(ownedLevels));
        if (!double.IsFinite(balance.AugmentationPriceMultiplier) || balance.AugmentationPriceMultiplier < 0d)
            throw new InvalidOperationException("The augmentation price multiplier must be finite and non-negative.");
        if (!double.IsFinite(balance.AugmentationQueuePriceGrowth) || balance.AugmentationQueuePriceGrowth < 1d)
            throw new InvalidOperationException("The augmentation queue price growth must be finite and at least 1.");
        if (!double.IsFinite(balance.RepeatableAugmentationCostGrowth) || balance.RepeatableAugmentationCostGrowth < 1d)
            throw new InvalidOperationException("The repeatable augmentation cost growth must be finite and at least 1.");

        var price = definition.BasePrice * ToDecimal(balance.AugmentationPriceMultiplier);
        price *= DecimalPower(ToDecimal(balance.AugmentationQueuePriceGrowth), queuedCount);
        if (definition.Repeatable)
            price *= DecimalPower(ToDecimal(balance.RepeatableAugmentationCostGrowth), ownedLevels);
        return price;
    }

    public static double CalculateReputationRequirement(
        AugmentationDefinition definition,
        int ownedLevels,
        BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(balance);
        if (ownedLevels < 0)
            throw new ArgumentOutOfRangeException(nameof(ownedLevels));
        if (!double.IsFinite(balance.AugmentationReputationMultiplier) || balance.AugmentationReputationMultiplier < 0d)
            throw new InvalidOperationException("The augmentation reputation multiplier must be finite and non-negative.");
        if (!double.IsFinite(balance.RepeatableAugmentationCostGrowth) || balance.RepeatableAugmentationCostGrowth < 1d)
            throw new InvalidOperationException("The repeatable augmentation cost growth must be finite and at least 1.");

        var repeatableFactor = definition.Repeatable
            ? Math.Pow(balance.RepeatableAugmentationCostGrowth, ownedLevels)
            : 1d;
        return definition.BaseReputation * balance.AugmentationReputationMultiplier * repeatableFactor;
    }

    public static bool IsSoldBy(AugmentationDefinition definition, string factionId)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Repeatable)
            return true;
        return !string.IsNullOrWhiteSpace(factionId) &&
               !definition.SellerFactionIds.IsDefault &&
               definition.SellerFactionIds.Contains(factionId, StringComparer.OrdinalIgnoreCase);
    }

    public static string? FindOfferSeller(AugmentationDefinition definition, IFactionStateView factions)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(factions);

        var joinedSeller = factions.Joined
            .Where(factionId => IsSoldBy(definition, factionId))
            .OrderByDescending(factions.GetReputation)
            .ThenBy(factionId => factionId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (joinedSeller is not null)
            return joinedSeller;

        if (definition.SellerFactionIds.IsDefaultOrEmpty)
            return null;
        return definition.SellerFactionIds
            .OrderBy(factionId => factionId, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    public static AugmentationAvailability GetAvailability(
        AugmentationDefinition definition,
        string? sellerFactionId,
        double sellerReputation,
        decimal price,
        double reputationRequired,
        decimal playerMoney,
        int ownedLevels,
        IFactionStateView factions,
        IAugmentationStateView augmentations)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(factions);
        ArgumentNullException.ThrowIfNull(augmentations);

        if (!definition.Repeatable && ownedLevels > 0)
            return AugmentationAvailability.AlreadyOwned;
        if (string.IsNullOrWhiteSpace(sellerFactionId) || !factions.IsJoined(sellerFactionId))
            return AugmentationAvailability.NeedsFactionMembership;
        if (definition.Prerequisites.IsDefaultOrEmpty is false &&
            definition.Prerequisites.Any(id => !augmentations.IsInstalled(id) && augmentations.GetQueuedCount(id) == 0))
        {
            return AugmentationAvailability.MissingPrerequisites;
        }
        if (sellerReputation < reputationRequired)
            return AugmentationAvailability.NeedsReputation;
        if (playerMoney < price)
            return AugmentationAvailability.NeedsMoney;
        return AugmentationAvailability.Available;
    }

    internal static AugmentationInstallProjection ProjectInstall(
        IReadOnlyDictionary<string, int> installed,
        IEnumerable<string> queued)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(queued);

        var levels = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, level) in installed)
            levels[id] = level;

        var steps = ImmutableArray.CreateBuilder<AugmentationInstallStep>();
        foreach (var id in queued)
        {
            var level = levels.GetValueOrDefault(id) + 1;
            levels[id] = level;
            steps.Add(new AugmentationInstallStep(id, level));
        }

        return new AugmentationInstallProjection(levels.ToImmutable(), steps.ToImmutable());
    }

    public static ImmutableArray<AugmentationEffectQueryResult> GetEffects(AugmentationDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Effects
            .OrderBy(pair => pair.Key)
            .Select(pair => new AugmentationEffectQueryResult(pair.Key, pair.Value))
            .ToImmutableArray();
    }

    private static decimal ToDecimal(double value) =>
        decimal.Parse(value.ToString("R", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);

    private static decimal DecimalPower(decimal value, int exponent)
    {
        var result = 1m;
        for (var index = 0; index < exponent; index++)
            result *= value;
        return result;
    }
}

internal sealed record AugmentationInstallStep(string Id, int Level);

internal sealed record AugmentationInstallProjection(
    ImmutableDictionary<string, int> Levels,
    ImmutableArray<AugmentationInstallStep> Steps);
