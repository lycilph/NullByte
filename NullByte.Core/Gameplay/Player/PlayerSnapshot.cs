using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

public sealed record SnapshotPlayer(
    decimal Money,
    double HackingExperience,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    ImmutableArray<string> DiscoveredServers);
