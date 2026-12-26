using NullByte.Core.Content;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Collections.Immutable;
using System.Globalization;
using RequirementsRecord = NullByte.Core.Content.Requirements;

namespace NullByte.Core.Gameplay.Requirements;

internal readonly record struct RequirementState(
    GameContent Content,
    BalanceConfig Balance,
    decimal Money,
    int InstalledAugmentations,
    Func<string, int> GetSkillLevel,
    Func<string, double> GetCompanyReputation,
    Func<string, bool> HasBackdoor);

internal static class RequirementRules
{
    public static RequirementState From(GameState state) => new(
        state.Content,
        state.Balance,
        state.Player.Money,
        state.Augmentations.InstalledCount,
        state.GetSkillLevel,
        state.Companies.GetReputation,
        hostname => state.Network.Find(hostname) is { HasBackdoor: true });

    public static RequirementState From(IGameMutableContext context) => new(
        context.Content,
        context.Balance,
        context.Player.Money,
        context.Augmentations.InstalledCount,
        context.GetSkillLevel,
        context.Companies.GetReputation,
        hostname => context.Network.Find(hostname) is { HasBackdoor: true });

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
        if (!requirements.BackdooredServers.IsDefault)
        {
            foreach (var hostname in requirements.BackdooredServers)
            {
                if (!state.HasBackdoor(hostname))
                    return false;
            }
        }
        foreach (var (companyId, reputation) in requirements.CompanyReputationRequirements)
        {
            if (state.GetCompanyReputation(companyId) < reputation)
                return false;
        }

        return true;
    }

    public static bool MeetsRank(
        RequirementState state,
        CompanyRankDefinition rank,
        string companyId)
    {
        ArgumentNullException.ThrowIfNull(rank);
        foreach (var (skillId, level) in rank.RequiredSkills)
        {
            if (state.GetSkillLevel(skillId) < level)
                return false;
        }
        if (!string.IsNullOrWhiteSpace(companyId) &&
            state.GetCompanyReputation(companyId) < rank.RequiredCompanyReputation)
        {
            return false;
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
        if (!requirements.BackdooredServers.IsDefault)
        {
            foreach (var hostname in requirements.BackdooredServers.Order(StringComparer.OrdinalIgnoreCase))
                items.Add($"Backdoor {hostname}");
        }
        foreach (var companyId in requirements.CompanyReputationRequirements.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            var threshold = requirements.CompanyReputationRequirements[companyId];
            if (threshold <= 0d)
                continue;
            var companyName = content.FindCompany(companyId)?.Name ?? companyId;
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{threshold:0.##} {companyName} reputation"));
        }
        return items.Count == 0 ? "No additional requirements" : string.Join(", ", items);
    }

    public static string FormatRank(
        GameContent content,
        CompanyDefinition company,
        CompanyRankDefinition rank)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(rank);

        var items = new List<string>();
        foreach (var skillId in rank.RequiredSkills.Keys.OrderBy(SkillName, StringComparer.OrdinalIgnoreCase))
        {
            var level = rank.RequiredSkills[skillId];
            if (level > 0)
                items.Add(string.Create(CultureInfo.InvariantCulture, $"{SkillName(skillId)} level {level}"));
        }
        if (rank.RequiredCompanyReputation > 0d)
        {
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{rank.RequiredCompanyReputation:0.##} {company.Name} reputation"));
        }
        return items.Count == 0 ? "No additional requirements" : string.Join(", ", items);
    }

    private static string SkillName(string skillId) =>
        SkillIds.GetDisplayName(skillId);
}
