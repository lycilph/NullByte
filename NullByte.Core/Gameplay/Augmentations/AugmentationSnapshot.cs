using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

public sealed record SnapshotInstalledAugmentation(string Id, int Level);

public sealed record SnapshotAugmentations(
    ImmutableArray<SnapshotInstalledAugmentation> Installed,
    ImmutableArray<string> Queued,
    int InstallCount);
