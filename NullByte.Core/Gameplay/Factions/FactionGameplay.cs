using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

public sealed record JoinFactionCommand(string FactionId) : ICommand<string>;

public sealed record StartFactionWorkCommand(
    string FactionId,
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<FactionWorkStartResult>;

public sealed record FactionWorkStartResult(
    string FactionId,
    FactionWorkKind WorkKind,
    ActivityMode Mode);

public sealed record GetFactionsQuery : IQuery<FactionsView>;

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

public sealed record FactionInvited(string FactionId) : GameEvent;

public sealed record FactionJoined(string FactionId) : GameEvent;
