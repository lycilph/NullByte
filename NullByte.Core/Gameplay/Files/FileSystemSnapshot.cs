namespace NullByte.Core.Gameplay.Files;

public sealed record SnapshotFile(string Hostname, string Path, string Content);

public sealed record SnapshotDirectory(string Hostname, string Path);
