using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;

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

public sealed record GetFactionsQuery : IQuery<FactionsQueryResult>;

public sealed record FactionInvited(string FactionId) : GameEvent;

public sealed record FactionJoined(string FactionId) : GameEvent;
