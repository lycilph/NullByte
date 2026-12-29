using System.Diagnostics;
using NullByte.Core.Gameplay;

namespace NullByte.Core.Views;

[DebuggerDisplay("Mode = {Mode}, server = {Player.CurrentServer}, money = {Player.Money}")]
public sealed record GameView(
    PlayerView Player,
    OperationsView Operations,
    UnlocksView Unlocks,
    NarrativeView Narrative,
    ActivityView? Activity = null,
    HardwareView? Hardware = null,
    BotnetView? Botnet = null,
    CloudServersView? CloudServers = null,
    GameMode Mode = GameMode.Tutorial);
