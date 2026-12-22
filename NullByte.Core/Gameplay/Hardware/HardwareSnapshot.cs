using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

public sealed record SnapshotHardware(
    ImmutableArray<string> PermanentOwned,
    ImmutableArray<string> RunOwned);
