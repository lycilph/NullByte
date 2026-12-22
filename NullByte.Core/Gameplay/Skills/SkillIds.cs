namespace NullByte.Core.Gameplay.Skills;

public static class SkillIds
{
    public const string Hacking = "hacking";
    public const string Charisma = "charisma";

    public static IReadOnlyList<string> All { get; } = [Hacking, Charisma];

    public static bool IsKnown(string? skillId) =>
        string.Equals(skillId, Hacking, StringComparison.Ordinal) ||
        string.Equals(skillId, Charisma, StringComparison.Ordinal);

    public static string GetDisplayName(string skillId) =>
        string.Equals(skillId, Hacking, StringComparison.Ordinal) ? "Hacking" :
        string.Equals(skillId, Charisma, StringComparison.Ordinal) ? "Charisma" :
        skillId;
}
