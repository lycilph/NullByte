using NullByte.Core.Content;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Collections.Immutable;
using System.Globalization;
using RequirementsRecord = NullByte.Core.Content.Requirements;

namespace NullByte.Core.Gameplay.Requirements;

internal static class RequirementRules
{
    public static bool Meets(GameState state, RequirementsRecord requirements, string? owningCompanyId = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(requirements);

        foreach (var (skillId, level) in requirements.Skills)
        {
            if (state.GetSkillLevel(skillId) < level)
                return false;
        }
        if (state.Player.Money < requirements.Money)
            return false;
        if (state.Augmentations.InstalledCount < requirements.InstalledAugmentations)
            return false;
        if (requirements.CompanyReputation > 0d)
        {
            var companyId = string.IsNullOrWhiteSpace(requirements.CompanyId)
                ? owningCompanyId
                : requirements.CompanyId;
            if (string.IsNullOrWhiteSpace(companyId) ||
                state.Companies.GetReputation(companyId) < requirements.CompanyReputation)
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
