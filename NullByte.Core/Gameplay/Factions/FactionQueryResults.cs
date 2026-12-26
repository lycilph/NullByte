using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

public sealed record FactionsQueryResult(ImmutableArray<FactionStandingQueryResult> Factions);

public sealed record FactionStandingQueryResult(
    string Id,
    string Name,
    string Description,
    bool IsInvited,
    bool IsJoined,
    double Reputation,
    double Favor,
    bool IsBlockedByEnemy,
    string RequirementsText,
    ImmutableArray<FactionWorkKind> WorkKinds,
    ImmutableArray<string> Enemies);
