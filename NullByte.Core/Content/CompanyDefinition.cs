using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CompanyDefinition(
    string Id,
    string Name,
    string Description,
    ImmutableArray<CompanyCareerDefinition> Careers)
{
    public CompanyCareerDefinition? FindCareer(string? careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId))
            return null;
        return Careers.FirstOrDefault(career =>
            string.Equals(career.Id, careerId.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public int FindCareerIndex(string? careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId))
            return -1;
        for (var index = 0; index < Careers.Length; index++)
        {
            if (string.Equals(Careers[index].Id, careerId.Trim(), StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return -1;
    }

    public CompanyRankDefinition? FindRank(string? careerId, string? rankId) =>
        FindCareer(careerId)?.FindRank(rankId);

    public ImmutableArray<CompanyRankDefinition> Ranks =>
        Careers.SelectMany(career => career.Ranks).ToImmutableArray();
}
