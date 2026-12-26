using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CompanyDefinition(
    string Id,
    string Name,
    string Description,
    ImmutableArray<CompanyRankDefinition> Ranks)
{
    public CompanyRankDefinition? FindRank(string? rankId)
    {
        if (string.IsNullOrWhiteSpace(rankId))
            return null;
        return Ranks.FirstOrDefault(rank =>
            string.Equals(rank.Id, rankId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public int FindRankIndex(string? rankId)
    {
        if (string.IsNullOrWhiteSpace(rankId))
            return -1;
        for (var index = 0; index < Ranks.Length; index++)
        {
            if (string.Equals(Ranks[index].Id, rankId.Trim(), StringComparison.OrdinalIgnoreCase))
                return index;
        }
        return -1;
    }
}
