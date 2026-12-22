using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record CompanyDefinition(
    string Id,
    string Name,
    string Description,
    ImmutableArray<CompanyRankDefinition> Ranks);
