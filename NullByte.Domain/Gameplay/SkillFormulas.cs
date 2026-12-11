using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Gameplay;

/// <summary>Converts accumulated skill experience into levels and required experience.</summary>
public sealed class SkillFormulas
{
    private readonly BalanceConfig balance;
    private readonly AugmentationModifiers modifiers;

    public SkillFormulas(BalanceConfig balance, AugmentationModifiers? modifiers = null)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
        this.modifiers = modifiers ?? AugmentationModifiers.Neutral;
    }

    public int CalculateLevel(SkillKind kind, double experience)
    {
        if (!double.IsFinite(experience) || experience < 0)
            throw new ArgumentOutOfRangeException(nameof(experience));

        var baseSkill = balance.SkillLogarithmMultiplier * Math.Log(experience + balance.SkillExperienceOffset)
            - balance.SkillLevelOffset;
        return Math.Max(1, (int)Math.Floor(baseSkill * GetMultiplier(kind) * modifiers.Get(AugmentationModifiers.SkillLevel(kind))));
    }

    public double CalculateExperienceForLevel(SkillKind kind, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        var multiplier = GetMultiplier(kind) * modifiers.Get(AugmentationModifiers.SkillLevel(kind));
        if (!double.IsFinite(multiplier) || multiplier <= 0)
            throw new InvalidOperationException($"The {kind} skill multiplier must be finite and positive.");

        var experience = Math.Max(0, Math.Exp((level / multiplier + balance.SkillLevelOffset)
            / balance.SkillLogarithmMultiplier) - balance.SkillExperienceOffset);
        while (CalculateLevel(kind, experience) < level)
            experience = Math.BitIncrement(experience);
        return experience;
    }

    public double ApplyExperienceModifier(SkillKind kind, double experience)
    {
        if (!double.IsFinite(experience) || experience < 0)
            throw new ArgumentOutOfRangeException(nameof(experience));
        return experience * modifiers.Get(AugmentationModifiers.SkillExperience(kind));
    }

    private double GetMultiplier(SkillKind kind) => kind switch
    {
        SkillKind.Hacking => balance.HackingSkillMultiplier,
        SkillKind.Strength => balance.StrengthSkillMultiplier,
        SkillKind.Defense => balance.DefenseSkillMultiplier,
        SkillKind.Dexterity => balance.DexteritySkillMultiplier,
        SkillKind.Agility => balance.AgilitySkillMultiplier,
        SkillKind.Charisma => balance.CharismaSkillMultiplier,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown skill.")
    };
}
