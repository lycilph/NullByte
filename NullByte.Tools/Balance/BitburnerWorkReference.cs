using NullByte.Core.Domain;

namespace NullByte.Tools.Balance;

public sealed record BitburnerWorkRank(
    string Career,
    string Title,
    double BaseSalaryPerSecond,
    IReadOnlyDictionary<SkillKind, double> ExperiencePerSecond,
    IReadOnlyDictionary<SkillKind, int> RequiredLevels,
    double RequiredReputation,
    IReadOnlyDictionary<SkillKind, double> Effectiveness,
    double ReputationMultiplier);

public static class BitburnerWorkReference
{
    public const int MaximumSkillLevel = 975;

    // Snapshot of bitburner-official/bitburner-src dev CompanyPositionsMetadata.ts.
    // Salary and experience values are converted from per-200-ms-cycle to per-second.
    public static IReadOnlyList<BitburnerWorkRank> Ranks { get; } =
    [
        new("software", "Junior Software Engineer", 165, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .25, [SkillKind.Charisma] = .1 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 1 }, 0, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 85, [SkillKind.Charisma] = 15 }, .9),
        new("software", "Senior Software Engineer", 400, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .5, [SkillKind.Charisma] = .25 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 51 }, 8_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 85, [SkillKind.Charisma] = 15 }, 1.1),
        new("software", "Lead Software Developer", 825, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 2, [SkillKind.Charisma] = .4 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 251, [SkillKind.Charisma] = 51 }, 40_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 80, [SkillKind.Charisma] = 20 }, 1.3),
        new("software", "Head of Software", 2_500, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 4, [SkillKind.Charisma] = .5 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 401, [SkillKind.Charisma] = 151 }, 200_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 75, [SkillKind.Charisma] = 25 }, 1.5),
        new("software", "Head of Engineering", 4_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 5, [SkillKind.Charisma] = 2.5 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 501, [SkillKind.Charisma] = 251 }, 400_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 75, [SkillKind.Charisma] = 25 }, 1.6),
        new("software", "Vice President of Technology", 8_250, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 5.5, [SkillKind.Charisma] = 2.5 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 501, [SkillKind.Charisma] = 251 }, 800_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 75, [SkillKind.Charisma] = 25 }, 1.6),
        new("software", "Chief Technology Officer", 11_550, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 6, [SkillKind.Charisma] = 3 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 601, [SkillKind.Charisma] = 401 }, 1_600_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 70, [SkillKind.Charisma] = 30 }, 1.75),
        new("software", "Chief Technology Officer (final)", 13_200, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 7.5, [SkillKind.Charisma] = 5 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 751, [SkillKind.Charisma] = 501 }, 3_200_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 65, [SkillKind.Charisma] = 35 }, 2),

        new("security", "Security Officer", 250, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .05, [SkillKind.Strength] = .2, [SkillKind.Defense] = .2, [SkillKind.Dexterity] = .2, [SkillKind.Agility] = .2, [SkillKind.Charisma] = .1 }, new Dictionary<SkillKind, int> { [SkillKind.Strength] = 51, [SkillKind.Defense] = 51, [SkillKind.Dexterity] = 51, [SkillKind.Agility] = 51, [SkillKind.Charisma] = 1 }, 0, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 5, [SkillKind.Strength] = 20, [SkillKind.Defense] = 20, [SkillKind.Dexterity] = 20, [SkillKind.Agility] = 20, [SkillKind.Charisma] = 15 }, 1),
        new("security", "Security Supervisor", 975, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .1, [SkillKind.Strength] = .5, [SkillKind.Defense] = .5, [SkillKind.Dexterity] = .5, [SkillKind.Agility] = .5, [SkillKind.Charisma] = .25 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 26, [SkillKind.Strength] = 151, [SkillKind.Defense] = 151, [SkillKind.Dexterity] = 151, [SkillKind.Agility] = 151, [SkillKind.Charisma] = 51 }, 8_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 10, [SkillKind.Strength] = 20, [SkillKind.Defense] = 20, [SkillKind.Dexterity] = 20, [SkillKind.Agility] = 20, [SkillKind.Charisma] = 10 }, 1.1),
        new("security", "Head of Security I", 3_300, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .1, [SkillKind.Strength] = .6, [SkillKind.Defense] = .6, [SkillKind.Dexterity] = .6, [SkillKind.Agility] = .6, [SkillKind.Charisma] = .4 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 26, [SkillKind.Strength] = 251, [SkillKind.Defense] = 251, [SkillKind.Dexterity] = 251, [SkillKind.Agility] = 251, [SkillKind.Charisma] = 101 }, 36_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 10, [SkillKind.Strength] = 15, [SkillKind.Defense] = 15, [SkillKind.Dexterity] = 15, [SkillKind.Agility] = 15, [SkillKind.Charisma] = 30 }, 1.25),
        new("security", "Head of Security II", 6_600, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = .25, [SkillKind.Strength] = .75, [SkillKind.Defense] = .75, [SkillKind.Dexterity] = .75, [SkillKind.Agility] = .75, [SkillKind.Charisma] = .75 }, new Dictionary<SkillKind, int> { [SkillKind.Hacking] = 51, [SkillKind.Strength] = 501, [SkillKind.Defense] = 501, [SkillKind.Dexterity] = 501, [SkillKind.Agility] = 501, [SkillKind.Charisma] = 151 }, 144_000, new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 10, [SkillKind.Strength] = 15, [SkillKind.Defense] = 15, [SkillKind.Dexterity] = 15, [SkillKind.Agility] = 15, [SkillKind.Charisma] = 30 }, 1.4),
    ];
}
