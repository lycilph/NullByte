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

    private static readonly string[] SkillNames =
        ["Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"];

    /// <returns>The canonical skill name (for example <c>Hacking</c>), or null when unknown.</returns>
    public static string? NormalizeSkill(string? skill)
    {
        if (string.IsNullOrWhiteSpace(skill))
            return null;
        var trimmed = skill.Trim();
        var normalized = char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
        return SkillNames.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            ? SkillNames.First(name => string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    public static ScriptApiException UnknownSkill(string skill) =>
        new("unknown-skill", $"Unknown skill '{skill}'. Expected one of: hacking, strength, defense, dexterity, agility, charisma.");

    public static string RequireName(string? value, string label) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ScriptApiException("invalid-argument", $"A {label} is required.")
            : value.Trim();
}
