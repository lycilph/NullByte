using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed record WorkRequirement(
    string Key,
    string Label,
    double Current,
    double Required,
    double Progress,
    bool IsMet,
    string ValueText,
    string StatusText,
    string AutomationName);

/// <summary>
/// Pure entry-rank, promotion and formatting helpers for the Work page.
/// </summary>
public static class WorkAdvisor
{
    public static string Monogram(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return "??";

        var words = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
            return string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]));
        return words[0].Length >= 2
            ? string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[0][1]))
            : char.ToUpperInvariant(words[0][0]).ToString();
    }

    public static bool MeetsRank(
        CompanyRankQueryResult rank,
        double reputation,
        IReadOnlyDictionary<string, SkillView> skills)
    {
        ArgumentNullException.ThrowIfNull(rank);
        ArgumentNullException.ThrowIfNull(skills);
        if (reputation < rank.RequiredCompanyReputation)
            return false;

        foreach (var (skillId, level) in rank.RequiredSkills)
        {
            var current = skills.TryGetValue(skillId, out var skill) ? skill.Level : 0;
            if (current < level)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Mirrors Core's FindHighestQualifiedRank: stop at the first unmet rank.
    /// </summary>
    public static int FindEntryRankIndex(
        CompanyCareerQueryResult career,
        double reputation,
        IReadOnlyDictionary<string, SkillView> skills)
    {
        ArgumentNullException.ThrowIfNull(career);
        ArgumentNullException.ThrowIfNull(skills);
        var highest = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            if (!MeetsRank(career.Ranks[index], reputation, skills))
                break;
            highest = index;
        }

        return highest;
    }

    public static int FindCurrentRankIndex(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(career);
        if (!company.IsEmployed ||
            !string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        for (var index = 0; index < career.Ranks.Length; index++)
        {
            if (career.Ranks[index].IsCurrent)
                return index;
        }

        return -1;
    }

    public static IReadOnlyList<WorkRequirement> NextPromotionRequirements(
        CompanyQueryResult company,
        CompanyCareerQueryResult career,
        int currentRankIndex,
        IReadOnlyDictionary<string, SkillView> skills)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(career);
        ArgumentNullException.ThrowIfNull(skills);
        if (currentRankIndex < 0 || currentRankIndex >= career.Ranks.Length - 1)
            return [];

        var next = career.Ranks[currentRankIndex + 1];
        var requirements = new List<WorkRequirement>();
        if (next.RequiredCompanyReputation > 0d)
        {
            requirements.Add(CreateRequirement(
                "reputation",
                $"{company.Name} reputation",
                company.Reputation,
                next.RequiredCompanyReputation));
        }

        foreach (var skillId in SkillIds.All)
        {
            if (!next.RequiredSkills.TryGetValue(skillId, out var required) || required <= 0)
                continue;
            var current = skills.TryGetValue(skillId, out var skill) ? skill.Level : 0;
            requirements.Add(CreateRequirement(skillId, SkillIds.GetDisplayName(skillId), current, required));
        }

        return requirements;
    }

    public static string FormatWeights(ImmutableDictionary<string, double> weights)
    {
        if (weights is null || weights.Count == 0)
            return "—";

        var entries = weights
            .Where(pair => double.IsFinite(pair.Value) && pair.Value > 0d)
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => SkillOrder(pair.Key))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .ToArray();
        var total = entries.Sum(pair => pair.Value);
        if (!double.IsFinite(total) || total <= 0d)
            return "—";

        return string.Join(
            " · ",
            entries.Select(pair => string.Create(
                CultureInfo.InvariantCulture,
                $"{SkillIds.GetDisplayName(pair.Key)} {pair.Value / total * 100d:0}%")));
    }

    public static string FormatSkillRates(ImmutableDictionary<string, double> experience)
    {
        if (experience is null || experience.Count == 0)
            return "—";

        var ordered = SkillIds.All
            .Concat(experience.Keys.Where(skillId => !SkillIds.All.Contains(skillId)).Order(StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Where(experience.ContainsKey)
            .Select(skillId => (SkillId: skillId, Rate: experience[skillId]))
            .Where(pair => double.IsFinite(pair.Rate) && pair.Rate > 0d)
            .Select(pair => string.Create(
                CultureInfo.InvariantCulture,
                $"{SkillIds.GetDisplayName(pair.SkillId)} +{pair.Rate:0.##} XP/s"))
            .ToArray();
        return ordered.Length == 0 ? "—" : string.Join(" · ", ordered);
    }

    public static string FormatSalaryRate(double salary) =>
        double.IsFinite(salary)
            ? string.Create(CultureInfo.InvariantCulture, $"${salary:0.##}/s")
            : "—";

    public static string FormatReputationRate(double rate) =>
        double.IsFinite(rate) && rate > 0d
            ? string.Create(CultureInfo.InvariantCulture, $"+{rate:0.###}/s")
            : "—";

    internal static int SkillOrder(string skillId)
    {
        for (var index = 0; index < SkillIds.All.Count; index++)
        {
            if (string.Equals(SkillIds.All[index], skillId, StringComparison.Ordinal))
                return index;
        }

        return int.MaxValue;
    }

    private static WorkRequirement CreateRequirement(string key, string label, double current, double required)
    {
        var safeRequired = required > 0d ? required : 0d;
        var safeCurrent = double.IsFinite(current) && current > 0d ? current : 0d;
        var met = safeRequired <= 0d || safeCurrent >= safeRequired;
        var progress = safeRequired <= 0d
            ? 1d
            : Math.Clamp(safeCurrent / safeRequired, 0d, 1d);
        var status = met
            ? "met"
            : string.Create(CultureInfo.InvariantCulture, $"needs {Math.Ceiling(safeRequired - safeCurrent):0.##}");
        var currentText = FormatValue(safeCurrent);
        var requiredText = FormatValue(safeRequired);
        var valueText = $"{currentText} / {requiredText} · {status}";
        var automationName = string.Create(
            CultureInfo.InvariantCulture,
            $"{label} {safeCurrent:0.##} of {safeRequired:0.##}, {status}");
        return new WorkRequirement(
            key,
            label,
            safeCurrent,
            safeRequired,
            progress,
            met,
            valueText,
            status,
            automationName);
    }

    private static string FormatValue(double value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value:0.##}");
}
