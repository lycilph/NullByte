using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Companies;

internal static class CompanyRules
{
    public static CompanyRankDefinition? FindRank(CompanyDefinition company, string? rankId)
    {
        ArgumentNullException.ThrowIfNull(company);
        if (string.IsNullOrWhiteSpace(rankId))
            return null;
        return company.Ranks.FirstOrDefault(rank =>
            string.Equals(rank.Id, rankId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static int FindRankIndex(CompanyDefinition company, string? rankId)
    {
        ArgumentNullException.ThrowIfNull(company);
        if (string.IsNullOrWhiteSpace(rankId))
            return -1;
        for (var index = 0; index < company.Ranks.Length; index++)
        {
            if (string.Equals(company.Ranks[index].Id, rankId.Trim(), StringComparison.OrdinalIgnoreCase))
                return index;
        }
        return -1;
    }

    public static bool MeetsRankRequirements(GameState state, CompanyDefinition company, CompanyRankDefinition rank) =>
        RequirementRules.Meets(state, rank.Requirements, company.Id);
}
