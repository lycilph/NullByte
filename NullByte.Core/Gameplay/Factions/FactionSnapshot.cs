using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

public sealed record SnapshotFaction(
    string Id,
    bool IsInvited,
    bool IsJoined,
    double Reputation,
    double Favor);

public sealed record SnapshotFactions(ImmutableArray<SnapshotFaction> Factions);
