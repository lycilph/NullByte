using NullByte.Core.Gameplay.Augmentations;

namespace NullByte.Core.Gameplay.Skills;

/// <summary>Pure level, experience-threshold and augmentation-modifier formulas shared by all skills.</summary>
internal static class SkillFormulas
{
    public static int CalculateLevel(string skillId, double experience, BalanceConfig balance, AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(modifiers);
        ValidateKnownSkill(skillId);

        return CalculateLevel(experience, balance, GetLevelMultiplier(skillId, modifiers));
    }

    public static int CalculateLevel(double experience, BalanceConfig balance, double skillMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(experience) || experience < 0d)
            throw new ArgumentOutOfRangeException(nameof(experience), "Experience must be finite and non-negative.");
        if (!double.IsFinite(skillMultiplier) || skillMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(skillMultiplier), "Skill multiplier must be finite and positive.");

        var baseSkill = balance.SkillLogarithmMultiplier * Math.Log(experience + balance.SkillExperienceOffset)
            - balance.SkillLevelOffset;
        return Math.Max(1, (int)Math.Floor(baseSkill * skillMultiplier));
    }

    public static double CalculateExperienceForLevel(
        string skillId,
        int level,
        BalanceConfig balance,
        AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(modifiers);
        ValidateKnownSkill(skillId);

        return CalculateExperienceForLevel(level, balance, GetLevelMultiplier(skillId, modifiers));
    }

    public static double CalculateExperienceForLevel(int level, BalanceConfig balance, double skillMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!double.IsFinite(balance.SkillLogarithmMultiplier) || balance.SkillLogarithmMultiplier <= 0d)
            throw new InvalidOperationException("The skill logarithm multiplier must be finite and positive.");
        if (!double.IsFinite(skillMultiplier) || skillMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(skillMultiplier), "Skill multiplier must be finite and positive.");

        var experience = Math.Max(0d, Math.Exp((level / skillMultiplier + balance.SkillLevelOffset) / balance.SkillLogarithmMultiplier)
            - balance.SkillExperienceOffset);
        while (CalculateLevel(experience, balance, skillMultiplier) < level)
            experience = Math.BitIncrement(experience);
        return experience;
    }

    public static double GetLevelMultiplier(string skillId, AugmentationModifiers modifiers) =>
        ApplyModifier(GetLevelModifier(skillId), modifiers);

    public static double GetExperienceMultiplier(string skillId, AugmentationModifiers modifiers) =>
        ApplyModifier(GetExperienceModifier(skillId), modifiers);

    private static double ApplyModifier(AugmentationModifier? modifier, AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        return modifier is null ? 1d : modifiers.Get(modifier.Value);
    }

    private static AugmentationModifier? GetLevelModifier(string skillId) => skillId switch
    {
        SkillIds.Hacking => AugmentationModifier.HackingSkill,
        SkillIds.Charisma => AugmentationModifier.CharismaSkill,
        _ => throw new ArgumentOutOfRangeException(nameof(skillId), skillId, "Unknown skill.")
    };

    private static AugmentationModifier? GetExperienceModifier(string skillId) => skillId switch
    {
        SkillIds.Hacking => AugmentationModifier.HackingExperience,
        SkillIds.Charisma => AugmentationModifier.CharismaExperience,
        _ => throw new ArgumentOutOfRangeException(nameof(skillId), skillId, "Unknown skill.")
    };

    private static void ValidateKnownSkill(string skillId)
    {
        if (!SkillIds.IsKnown(skillId))
            throw new ArgumentOutOfRangeException(nameof(skillId), skillId, "Unknown skill.");
    }
}
