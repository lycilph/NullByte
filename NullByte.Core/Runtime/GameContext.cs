using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal sealed class GameContext(
    GameState state,
    GameSetup setup,
    GameClock clock,
    Action<GameEvent>? emit = null,
    Func<PrestigeResetResult>? prestige = null,
    TimeSpan fixedStep = default) : IGameContext
{
    public GameSetup Setup { get; } = setup;

    public GameClock Clock { get; } = clock;

    public GameMode Mode => state.Mode;

    public PlayerState Player => state.Player;

    public NetworkState Network => state.Network;

    public FileSystemState Files => state.Files;

    public OperationsState Operations => state.Operations;

    public ActivityState Activities => state.Activities;

    public CompanyState Companies => state.Companies;

    public FactionState Factions => state.Factions;

    public AugmentationState Augmentations => state.Augmentations;

    public HardwareState Hardware => state.Hardware;

    public ProgramState Programs => state.Programs;

    public BotnetState Botnet => state.Botnet;

    public ChronicleState Chronicle => state.Chronicle;

    public ScriptState Scripts => state.Scripts;

    public DeterministicRandom Random => state.Random;

    public TimeSpan FixedStep { get; } = fixedStep;

    public void Emit(GameEvent gameEvent) =>
        (emit ?? throw new InvalidOperationException(
            "Events can only be emitted during command or update execution."))(gameEvent);

    public PrestigeResetResult Prestige() =>
        (prestige ?? throw new InvalidOperationException(
            "Prestige is only available during command execution."))();

    public void SetSpeed(double speed) => state.Speed = speed;

    public void SetPaused(bool paused) => state.IsPaused = paused;

    public bool IsCapabilityAvailable(string unlockId) =>
        state.Mode == GameMode.Freeplay || state.Chronicle.IsUnlocked(unlockId);

    public GameSnapshot CaptureSnapshot() => state.CaptureSnapshot(Clock.Elapsed);
}
