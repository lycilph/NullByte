namespace NullByte.Core.Domain.Progression;

/// <summary>
/// A part of the game that augmentations can make better. Each one is a multiplier:
/// 1.0 changes nothing, 1.1 is ten percent more.
/// </summary>
public enum ModifierKind
{
    HackingSkill,
    StrengthSkill,
    DefenseSkill,
    DexteritySkill,
    AgilitySkill,
    CharismaSkill,

    HackingExperience,
    StrengthExperience,
    DefenseExperience,
    DexterityExperience,
    AgilityExperience,
    CharismaExperience,

    HackingChance,
    HackingMoney,
    HackingSpeed,
    HackingGrow,

    JobSalary,
    JobReputation,
    FactionReputation,

    CrimeMoney,
    CrimeSuccess,

    BotnetProduction,

    /// <summary>What botnet nodes cost to buy and upgrade. A value below 1.0 is a discount.</summary>
    BotnetCost
}

/// <summary>Maps skills to the modifiers that belong to them.</summary>
public static class ModifierKinds
{
    /// <summary>The modifier that raises the level a skill reaches from its experience.</summary>
    public static ModifierKind SkillLevel(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => ModifierKind.HackingSkill,
        SkillKind.Strength => ModifierKind.StrengthSkill,
        SkillKind.Defense => ModifierKind.DefenseSkill,
        SkillKind.Dexterity => ModifierKind.DexteritySkill,
        SkillKind.Agility => ModifierKind.AgilitySkill,
        SkillKind.Charisma => ModifierKind.CharismaSkill,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };

    /// <summary>The modifier that raises the experience a skill gains.</summary>
    public static ModifierKind Experience(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => ModifierKind.HackingExperience,
        SkillKind.Strength => ModifierKind.StrengthExperience,
        SkillKind.Defense => ModifierKind.DefenseExperience,
        SkillKind.Dexterity => ModifierKind.DexterityExperience,
        SkillKind.Agility => ModifierKind.AgilityExperience,
        SkillKind.Charisma => ModifierKind.CharismaExperience,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };
}
