using NullByte.Core.Content;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Collections.Immutable;
using System.Globalization;
using RequirementsRecord = NullByte.Core.Content.Requirements;

namespace NullByte.Core.Gameplay.Requirements;

internal readonly record struct RequirementState(
    GameContent Content,
    decimal Money,
    int InstalledAugmentations,
    Func<string, int> GetSkillLevel,
    Func<string, double> GetCompanyReputation,
    Func<string, bool> HasBackdoor);

internal static class RequirementRules
{
    public static RequirementState From(GameState state) => new(
        state.Content,
        state.Player.Money,
        state.Augmentations.InstalledCount,
        state.GetSkillLevel,
        state.Companies.GetReputation,
        hostname => state.Network.Find(hostname) is { HasBackdoor: true });

    public static RequirementState From(IGameContext context) => new(
        context.Content,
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
        return Describe(state, requirements).All(row => row.IsMet);
    }

    public static ImmutableArray<FactionRequirementQueryResult> Describe(
        RequirementState state,
        RequirementsRecord requirements)
    {
        ArgumentNullException.ThrowIfNull(requirements);

        var items = ImmutableArray.CreateBuilder<FactionRequirementQueryResult>();
        foreach (var skillId in requirements.Skills.Keys.OrderBy(SkillIds.GetDisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var level = requirements.Skills[skillId];
            if (level <= 0)
                continue;

            var current = state.GetSkillLevel(skillId);
            items.Add(new FactionRequirementQueryResult(
                RequirementKind.Skill,
                SkillIds.GetDisplayName(skillId),
                current.ToString(CultureInfo.InvariantCulture),
                level.ToString(CultureInfo.InvariantCulture),
                current >= level));
        }

        if (requirements.Money > 0m)
        {
            items.Add(new FactionRequirementQueryResult(
                RequirementKind.Money,
                "Money",
                string.Create(CultureInfo.InvariantCulture, $"${state.Money:N0}"),
                string.Create(CultureInfo.InvariantCulture, $"${requirements.Money:N0}"),
                state.Money >= requirements.Money));
        }

        if (requirements.InstalledAugmentations > 0)
        {
            items.Add(new FactionRequirementQueryResult(
                RequirementKind.InstalledAugmentations,
                "Installed augmentations",
                state.InstalledAugmentations.ToString(CultureInfo.InvariantCulture),
                requirements.InstalledAugmentations.ToString(CultureInfo.InvariantCulture),
                state.InstalledAugmentations >= requirements.InstalledAugmentations));
        }

        if (!requirements.BackdooredServers.IsDefault)
        {
            foreach (var hostname in requirements.BackdooredServers.Order(StringComparer.OrdinalIgnoreCase))
            {
                var hasBackdoor = state.HasBackdoor(hostname);
                items.Add(new FactionRequirementQueryResult(
                    RequirementKind.Backdoor,
                    $"Backdoor {hostname}",
                    hasBackdoor ? "Yes" : "No",
                    "Yes",
                    hasBackdoor));
            }
        }

        foreach (var companyId in requirements.CompanyReputationRequirements.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            var threshold = requirements.CompanyReputationRequirements[companyId];
            if (threshold <= 0d)
                continue;

            var current = state.GetCompanyReputation(companyId);
            var companyName = state.Content.FindCompany(companyId)?.Name ?? companyId;
            items.Add(new FactionRequirementQueryResult(
                RequirementKind.CompanyReputation,
                $"{companyName} reputation",
                current.ToString("0.##", CultureInfo.InvariantCulture),
                threshold.ToString("0.##", CultureInfo.InvariantCulture),
                current >= threshold));
        }

        return items.ToImmutable();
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
        foreach (var skillId in requirements.Skills.Keys.OrderBy(SkillIds.GetDisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var level = requirements.Skills[skillId];
            if (level > 0)
            {
                items.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{SkillIds.GetDisplayName(skillId)} level {level}"));
            }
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
        foreach (var skillId in rank.RequiredSkills.Keys.OrderBy(SkillIds.GetDisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var level = rank.RequiredSkills[skillId];
            if (level > 0)
                items.Add(string.Create(CultureInfo.InvariantCulture, $"{SkillIds.GetDisplayName(skillId)} level {level}"));
        }
        if (rank.RequiredCompanyReputation > 0d)
        {
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{rank.RequiredCompanyReputation:0.##} {company.Name} reputation"));
        }
        return items.Count == 0 ? "No additional requirements" : string.Join(", ", items);
    }
}
