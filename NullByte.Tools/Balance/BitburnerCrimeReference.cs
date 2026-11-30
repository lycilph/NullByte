using NullByte.Core.Domain;

namespace NullByte.Tools.Balance;

/// <summary>
/// A read-only snapshot of Bitburner's crime definitions, transcribed from
/// bitburner-official/bitburner-src at dev on 2026-11-30.
/// This is reference data only; it is deliberately not part of game configuration.
/// </summary>
public static class BitburnerCrimeReference
{
    /// <summary>
    /// Bitburner's base maximum skill level used by Crime.successRate().
    /// Intelligence and external multipliers are omitted from this baseline model.
    /// </summary>
    public const int MaximumSkillLevel = 975;

    public const string SourceUrl =
        "https://github.com/bitburner-official/bitburner-src/blob/dev/src/Crime/Crimes.ts";

    public const string FormulaSourceUrl =
        "https://github.com/bitburner-official/bitburner-src/blob/dev/src/Crime/Crime.ts";

    public static IReadOnlyList<BitburnerCrimeDefinition> Crimes { get; } =
    [
        new("shoplift", 2, 15_000, 0.05,
            Weights((SkillKind.Dexterity, 1), (SkillKind.Agility, 1)),
            Experience((SkillKind.Dexterity, 2), (SkillKind.Agility, 2))),

        new("rob-store", 60, 400_000, 0.2,
            Weights((SkillKind.Hacking, 0.5), (SkillKind.Dexterity, 2), (SkillKind.Agility, 1)),
            Experience((SkillKind.Hacking, 30), (SkillKind.Dexterity, 45), (SkillKind.Agility, 45))),

        new("mug", 4, 36_000, 0.2,
            Weights((SkillKind.Strength, 1.5), (SkillKind.Defense, 0.5), (SkillKind.Dexterity, 1.5), (SkillKind.Agility, 0.5)),
            Experience((SkillKind.Strength, 3), (SkillKind.Defense, 3), (SkillKind.Dexterity, 3), (SkillKind.Agility, 3))),

        new("larceny", 90, 800_000, 1.0 / 3.0,
            Weights((SkillKind.Hacking, 0.5), (SkillKind.Dexterity, 1), (SkillKind.Agility, 1)),
            Experience((SkillKind.Hacking, 45), (SkillKind.Dexterity, 60), (SkillKind.Agility, 60))),

        new("deal-drugs", 10, 120_000, 1,
            Weights((SkillKind.Charisma, 3), (SkillKind.Dexterity, 2), (SkillKind.Agility, 1)),
            Experience((SkillKind.Dexterity, 5), (SkillKind.Agility, 5), (SkillKind.Charisma, 10))),

        new("bond-forgery", 300, 4_500_000, 0.5,
            Weights((SkillKind.Hacking, 0.05), (SkillKind.Dexterity, 1.25)),
            Experience((SkillKind.Hacking, 100), (SkillKind.Dexterity, 150), (SkillKind.Charisma, 15))),

        new("traffick-arms", 40, 600_000, 2,
            Weights((SkillKind.Strength, 1), (SkillKind.Defense, 1), (SkillKind.Dexterity, 1), (SkillKind.Agility, 1), (SkillKind.Charisma, 1)),
            Experience((SkillKind.Strength, 20), (SkillKind.Defense, 20), (SkillKind.Dexterity, 20), (SkillKind.Agility, 20), (SkillKind.Charisma, 40))),

        new("homicide", 3, 45_000, 1,
            Weights((SkillKind.Strength, 2), (SkillKind.Defense, 2), (SkillKind.Dexterity, 0.5), (SkillKind.Agility, 0.5)),
            Experience((SkillKind.Strength, 2), (SkillKind.Defense, 2), (SkillKind.Dexterity, 2), (SkillKind.Agility, 2))),

        new("grand-theft-auto", 80, 1_600_000, 8,
            Weights((SkillKind.Hacking, 1), (SkillKind.Strength, 1), (SkillKind.Dexterity, 4), (SkillKind.Agility, 2), (SkillKind.Charisma, 2)),
            Experience((SkillKind.Strength, 20), (SkillKind.Defense, 20), (SkillKind.Dexterity, 20), (SkillKind.Agility, 80), (SkillKind.Charisma, 40))),

        new("kidnap", 120, 3_600_000, 5,
            Weights((SkillKind.Charisma, 1), (SkillKind.Strength, 1), (SkillKind.Dexterity, 1), (SkillKind.Agility, 1)),
            Experience((SkillKind.Strength, 80), (SkillKind.Defense, 80), (SkillKind.Dexterity, 80), (SkillKind.Agility, 80), (SkillKind.Charisma, 80))),

        new("assassination", 300, 12_000_000, 8,
            Weights((SkillKind.Strength, 1), (SkillKind.Dexterity, 2), (SkillKind.Agility, 1)),
            Experience((SkillKind.Strength, 300), (SkillKind.Defense, 300), (SkillKind.Dexterity, 300), (SkillKind.Agility, 300))),

        new("heist", 600, 120_000_000, 18,
            Weights((SkillKind.Hacking, 1), (SkillKind.Strength, 1), (SkillKind.Defense, 1), (SkillKind.Dexterity, 1), (SkillKind.Agility, 1), (SkillKind.Charisma, 1)),
            Experience((SkillKind.Hacking, 450), (SkillKind.Strength, 450), (SkillKind.Defense, 450), (SkillKind.Dexterity, 450), (SkillKind.Agility, 450), (SkillKind.Charisma, 450)))
    ];

    private static IReadOnlyDictionary<SkillKind, double> Weights(
        params (SkillKind Skill, double Weight)[] values)
        => values.ToDictionary(value => value.Skill, value => value.Weight);

    private static IReadOnlyDictionary<SkillKind, double> Experience(
        params (SkillKind Skill, double Amount)[] values)
        => values.ToDictionary(value => value.Skill, value => value.Amount);
}

public sealed record BitburnerCrimeDefinition(
    string Name,
    double DurationSeconds,
    double Money,
    double Difficulty,
    IReadOnlyDictionary<SkillKind, double> SuccessWeights,
    IReadOnlyDictionary<SkillKind, double> Experience);
