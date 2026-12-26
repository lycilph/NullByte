using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay.Files;

public sealed record SnapshotFile(ServerId ServerId, string Path, string Content);

public sealed record SnapshotDirectory(ServerId ServerId, string Path);
