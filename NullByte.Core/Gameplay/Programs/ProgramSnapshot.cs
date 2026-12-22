using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Programs;

public sealed record SnapshotPrograms(ImmutableArray<string> Owned);
