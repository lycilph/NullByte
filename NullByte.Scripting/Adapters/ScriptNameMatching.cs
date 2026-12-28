using NullByte.Core.Gameplay.Skills;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal static class ScriptNameMatching
{
    public static bool Matches(string? candidate, string key) =>
        !string.IsNullOrWhiteSpace(candidate) &&
        string.Equals(candidate.Trim(), key.Trim(), StringComparison.OrdinalIgnoreCase);

    public static T? Find<T>(IEnumerable<T> items, string? key, Func<T, string> id, Func<T, string> name)
        where T : class =>
        string.IsNullOrWhiteSpace(key)
            ? null
            : items.FirstOrDefault(item => Matches(id(item), key) || Matches(name(item), key));

    /// <summary>Normalizes a skill id or display name to the canonical catalogue id, or null when unknown.</summary>
    public static string? NormalizeSkill(string? skill)
    {
        if (string.IsNullOrWhiteSpace(skill))
            return null;
        var trimmed = skill.Trim();
        foreach (var id in SkillIds.All)
        {
            if (Matches(id, trimmed) || Matches(SkillIds.GetDisplayName(id), trimmed))
                return id;
        }

        return null;
    }

    public static ScriptApiException UnknownSkill(string? skill) =>
        new(
            "unknown-skill",
            $"Unknown skill '{skill}'. Expected one of: hacking, strength, defense, dexterity, agility, charisma.");

    public static string RequireName(string? value, string label) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ScriptApiException("invalid-argument", $"A {label} is required.")
            : value.Trim();
}
