using NullByte.Core.Gameplay;

namespace NullByte.Core.Views;

public sealed record GameView(
    PlayerView Player,
    OperationsView Operations,
    UnlocksView Unlocks,
    NarrativeView Narrative,
    ActivityView? Activity = null,
    HardwareView? Hardware = null,
    BotnetView? Botnet = null,
    CloudServersView? CloudServers = null,
    ProgressionMode Mode = ProgressionMode.Tutorial);
