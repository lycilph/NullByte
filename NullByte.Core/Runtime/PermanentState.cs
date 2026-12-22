using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed record PermanentState(
    ImmutableDictionary<string, int> InstalledAugmentations,
    int InstallCount,
    ImmutableDictionary<string, double> FactionFavor,
    ImmutableArray<string> PermanentHardwareIds,
    PermanentProgression Progression,
    ImmutableArray<SnapshotFile> HomeFiles,
    ImmutableArray<SnapshotDirectory> HomeDirectories);
