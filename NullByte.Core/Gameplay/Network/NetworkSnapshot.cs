using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

public sealed record SnapshotServer(
    ServerId ServerId,
    string Hostname,
    bool IsCloudServer,
    double RamGb,
    decimal Money,
    double Security,
    ImmutableArray<ServerPort> OpenPorts = default,
    bool HasRootAccess = false,
    bool HasBackdoor = false);
