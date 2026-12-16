using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record Career(string Id, ImmutableArray<JobRank> Ranks);
