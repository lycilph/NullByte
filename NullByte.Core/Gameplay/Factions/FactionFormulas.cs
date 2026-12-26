using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal static class FactionFormulas
{
    private static readonly IReadOnlyDictionary<FactionWorkKind, ImmutableDictionary<string, double>> WorkWeights =
        new Dictionary<FactionWorkKind, ImmutableDictionary<string, double>>
        {
            [FactionWorkKind.Hacking] = ImmutableDictionary<string, double>.Empty
                .Add(SkillIds.Hacking, 1.0d),
            [FactionWorkKind.Field] = ImmutableDictionary<string, double>.Empty
                .Add(SkillIds.Hacking, 0.1d)
                .Add(SkillIds.Strength, 0.1d)
                .Add(SkillIds.Defense, 0.1d)
                .Add(SkillIds.Dexterity, 0.1d)
                .Add(SkillIds.Agility, 0.1d)
                .Add(SkillIds.Charisma, 0.5d),
            [FactionWorkKind.Security] = ImmutableDictionary<string, double>.Empty
                .Add(SkillIds.Hacking, 0.1d)
                .Add(SkillIds.Strength, 0.2d)
                .Add(SkillIds.Defense, 0.2d)
                .Add(SkillIds.Dexterity, 0.2d)
                .Add(SkillIds.Agility, 0.2d)
                .Add(SkillIds.Charisma, 0.1d)
        };

    public static IReadOnlyCollection<string> WorkSkills(FactionWorkKind kind) =>
        WorkWeights.TryGetValue(kind, out var weights)
            ? weights.Keys.ToArray()
            : throw new ArgumentOutOfRangeException(nameof(kind));

    public static (double ReputationPerSecond, ImmutableDictionary<string, double> ExperiencePerSecond) CalculateWorkRates(
        FactionWorkKind workKind,
        double favor,
        ActivityMode mode,
        BalanceConfig balance,
        AugmentationModifiers modifiers,
        Func<string, int> getSkillLevel)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(modifiers);
        ArgumentNullException.ThrowIfNull(getSkillLevel);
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
        if (!WorkWeights.TryGetValue(workKind, out var weights))
            throw new ArgumentOutOfRangeException(nameof(workKind));

        var rewardFactor = ActivityFormulas.RewardFactor(mode, balance);
        var workFactor = workKind switch
        {
            FactionWorkKind.Hacking => 1.0d,
            FactionWorkKind.Field => balance.FactionFieldWorkFactor,
            FactionWorkKind.Security => balance.FactionSecurityWorkFactor,
            _ => throw new ArgumentOutOfRangeException(nameof(workKind))
        };
        var weightedLevel = weights.Sum(pair => pair.Value * getSkillLevel(pair.Key));
        var reputation = balance.FactionWorkReputationPerSecond *
                         weightedLevel /
                         balance.FactionReputationSkillDivisor *
                         workFactor *
                         (1d + favor * balance.FavorReputationBonusPerPoint) *
                         balance.FactionReputationMultiplier *
                         modifiers.Get(AugmentationModifier.FactionReputation) *
                         rewardFactor;
        var experience = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var (skillId, weight) in weights)
        {
            experience[skillId] = weight *
                balance.FactionWorkExperiencePerSecond *
                rewardFactor *
                SkillFormulas.GetExperienceMultiplier(skillId, modifiers);
        }
        return (reputation, experience.ToImmutable());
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
