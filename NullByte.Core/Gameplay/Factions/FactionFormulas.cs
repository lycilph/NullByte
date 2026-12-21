using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal static class FactionFormulas
{
    public static (double ReputationPerSecond, double HackingExperiencePerSecond) CalculateWorkRates(
        int hackingLevel,
        double favor,
        ActivityMode mode,
        BalanceConfig balance,
        AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(modifiers);
        if (hackingLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(hackingLevel), "Hacking level must be at least 1.");
        if (!double.IsFinite(favor) || favor < 0d)
            throw new ArgumentOutOfRangeException(nameof(favor), "Faction favor must be finite and non-negative.");
        if (!double.IsFinite(balance.FactionWorkReputationPerSecond) || balance.FactionWorkReputationPerSecond < 0d)
            throw new InvalidOperationException("The faction work reputation rate must be finite and non-negative.");
        if (!double.IsFinite(balance.FactionReputationSkillDivisor) || balance.FactionReputationSkillDivisor <= 0d)
            throw new InvalidOperationException("The faction reputation skill divisor must be finite and positive.");
        if (!double.IsFinite(balance.FactionWorkExperiencePerSecond) || balance.FactionWorkExperiencePerSecond < 0d)
            throw new InvalidOperationException("The faction work experience rate must be finite and non-negative.");
        if (!double.IsFinite(balance.FactionReputationMultiplier) || balance.FactionReputationMultiplier < 0d)
            throw new InvalidOperationException("The faction reputation multiplier must be finite and non-negative.");
        if (!double.IsFinite(balance.FavorReputationBonusPerPoint) || balance.FavorReputationBonusPerPoint < 0d)
            throw new InvalidOperationException("The favor reputation bonus must be finite and non-negative.");

        var rewardFactor = ActivityFormulas.RewardFactor(mode, balance);
        var reputation = balance.FactionWorkReputationPerSecond *
                         hackingLevel /
                         balance.FactionReputationSkillDivisor *
                         (1d + favor * balance.FavorReputationBonusPerPoint) *
                         balance.FactionReputationMultiplier *
                         modifiers.Get(AugmentationModifier.FactionReputation) *
                         rewardFactor;
        var experience = balance.FactionWorkExperiencePerSecond *
                         rewardFactor *
                         modifiers.Get(AugmentationModifier.HackingExperience);
        return (reputation, experience);
    }

    public static ImmutableDictionary<string, double> ConvertReputationToFavor(
        IReadOnlyDictionary<string, double> existingFavor,
        IReadOnlyDictionary<string, double> reputation,
        BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(existingFavor);
        ArgumentNullException.ThrowIfNull(reputation);
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(balance.FavorReputationBase) || balance.FavorReputationBase <= 0d)
            throw new InvalidOperationException("The favor reputation base must be finite and positive.");
        if (!double.IsFinite(balance.FavorReputationGrowth) || balance.FavorReputationGrowth < 1d)
            throw new InvalidOperationException("The favor reputation growth must be finite and at least 1.");

        var result = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in existingFavor)
        {
            if (!double.IsFinite(pair.Value) || pair.Value < 0d)
                throw new ArgumentOutOfRangeException(nameof(existingFavor), "Faction favor must be finite and non-negative.");
            if (pair.Value > 0d)
                result[pair.Key] = pair.Value;
        }

        foreach (var factionId in existingFavor.Keys.Concat(reputation.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var favor = existingFavor.GetValueOrDefault(factionId);
            var remaining = reputation.GetValueOrDefault(factionId);
            if (!double.IsFinite(remaining) || remaining < 0d)
                throw new ArgumentOutOfRangeException(nameof(reputation), "Faction reputation must be finite and non-negative.");

            while (remaining >= balance.FavorReputationBase * Math.Pow(balance.FavorReputationGrowth, favor))
            {
                remaining -= balance.FavorReputationBase * Math.Pow(balance.FavorReputationGrowth, favor);
                favor += 1d;
            }

            if (favor > 0d)
                result[factionId] = favor;
        }

        return result.ToImmutable();
    }
}
