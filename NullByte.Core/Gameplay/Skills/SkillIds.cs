namespace NullByte.Core.Gameplay.Skills;

public static class SkillIds
{
    public const string Hacking = "hacking";
    public const string Strength = "strength";
    public const string Defense = "defense";
    public const string Dexterity = "dexterity";
    public const string Agility = "agility";
    public const string Charisma = "charisma";

    public static IReadOnlyList<string> All { get; } =
        [Hacking, Strength, Defense, Dexterity, Agility, Charisma];

    public static bool IsKnown(string? skillId) =>
        string.Equals(skillId, Hacking, StringComparison.Ordinal) ||
        string.Equals(skillId, Strength, StringComparison.Ordinal) ||
        string.Equals(skillId, Defense, StringComparison.Ordinal) ||
        string.Equals(skillId, Dexterity, StringComparison.Ordinal) ||
        string.Equals(skillId, Agility, StringComparison.Ordinal) ||
        string.Equals(skillId, Charisma, StringComparison.Ordinal);

    public static string GetDisplayName(string skillId) =>
        string.Equals(skillId, Hacking, StringComparison.Ordinal) ? "Hacking" :
        string.Equals(skillId, Strength, StringComparison.Ordinal) ? "Strength" :
        string.Equals(skillId, Defense, StringComparison.Ordinal) ? "Defense" :
        string.Equals(skillId, Dexterity, StringComparison.Ordinal) ? "Dexterity" :
        string.Equals(skillId, Agility, StringComparison.Ordinal) ? "Agility" :
        string.Equals(skillId, Charisma, StringComparison.Ordinal) ? "Charisma" :
        skillId;
}
