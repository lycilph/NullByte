using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record FactionsView(ImmutableArray<FactionStandingView> Factions);

public sealed record FactionStandingView(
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
