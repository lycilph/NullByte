using NullByte.Core.Content;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Globalization;
using RequirementsRecord = NullByte.Core.Content.Requirements;

namespace NullByte.Core.Gameplay.Requirements;

internal readonly record struct RequirementState(
    GameContent Content,
    BalanceConfig Balance,
    decimal Money,
    int InstalledAugmentations,
    Func<string, int> GetSkillLevel,
    Func<string, double> GetCompanyReputation);

internal static class RequirementRules
{
    public static RequirementState From(GameState state) => new(
        state.Content,
        state.Balance,
        state.Player.Money,
        state.Augmentations.InstalledCount,
        state.GetSkillLevel,
        state.Companies.GetReputation);

    public static RequirementState From(IGameMutableContext context) => new(
        context.Content,
        context.Balance,
        context.Player.Money,
        context.Augmentations.InstalledCount,
        context.GetSkillLevel,
        context.Companies.GetReputation);

    public static bool Meets(
        RequirementState state,
        RequirementsRecord requirements,
        string? owningCompanyId = null)
    {
        ArgumentNullException.ThrowIfNull(requirements);

        foreach (var (skillId, level) in requirements.Skills)
        {
            if (state.GetSkillLevel(skillId) < level)
                return false;
        }
        if (state.Money < requirements.Money)
            return false;
        if (state.InstalledAugmentations < requirements.InstalledAugmentations)
            return false;
        if (requirements.CompanyReputation > 0d)
        {
            var companyId = string.IsNullOrWhiteSpace(requirements.CompanyId)
                ? owningCompanyId
                : requirements.CompanyId;
            if (string.IsNullOrWhiteSpace(companyId) ||
                state.GetCompanyReputation(companyId) < requirements.CompanyReputation)
            {
                return false;
            }
        }

        return true;
    }

    public static string Format(GameContent content, RequirementsRecord requirements)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(requirements);

        var items = new List<string>();
        foreach (var skillId in requirements.Skills.Keys.OrderBy(SkillName, StringComparer.OrdinalIgnoreCase))
        {
            var level = requirements.Skills[skillId];
            if (level > 0)
                items.Add(string.Create(CultureInfo.InvariantCulture, $"{SkillName(skillId)} level {level}"));
        }
        if (requirements.Money > 0m)
            items.Add(string.Create(CultureInfo.InvariantCulture, $"${requirements.Money:N0}"));
        if (requirements.InstalledAugmentations > 0)
        {
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{requirements.InstalledAugmentations} installed augmentation(s)"));
        }
        if (requirements.CompanyReputation > 0d)
        {
            var companyId = requirements.CompanyId;
            var companyName = content.FindCompany(companyId)?.Name ?? companyId;
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{requirements.CompanyReputation:0.##} {companyName} reputation"));
        }
        return items.Count == 0 ? "No additional requirements" : string.Join(", ", items);
    }

    private static string SkillName(string skillId) =>
        SkillIds.GetDisplayName(skillId);
}
