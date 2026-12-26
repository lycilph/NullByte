using NullByte.Core.Content;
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
using NullByte.Core.Gameplay.Skills;

namespace NullByte.Core.Runtime;

internal abstract class GameMutableContextBase(
    GameState state,
    GameSetup setup,
    GameClock clock,
    Action<GameEvent> emit)
{
    protected GameState State { get; } = state;

    public GameSetup Setup { get; } = setup;

    public GameClock Clock { get; } = clock;

    public ProgressionMode Mode => State.Mode;

    public GameContent Content => Setup.Content;

    public BalanceConfig Balance => Setup.Balance;

    public PlayerState Player => State.Player;

    public NetworkState Network => State.Network;

    public FileSystemState Files => State.Files;

    public OperationsState Operations => State.Operations;

    public ActivityState Activities => State.Activities;

    public CompanyState Companies => State.Companies;

    public FactionState Factions => State.Factions;

    public AugmentationState Augmentations => State.Augmentations;

    public HardwareState Hardware => State.Hardware;

    public ProgramState Programs => State.Programs;

    public BotnetState Botnet => State.Botnet;

    public ChronicleState Chronicle => State.Chronicle;

    public DeterministicRandom Random => State.Random;

    public void Emit(GameEvent gameEvent) => emit(gameEvent);

    public void SetSpeed(double speed) => State.Speed = speed;

    public void SetPaused(bool paused) => State.IsPaused = paused;

    public bool IsCapabilityAvailable(string unlockId) =>
        State.Mode == ProgressionMode.Freeplay || State.Chronicle.IsUnlocked(unlockId);

    public int GetSkillLevel(string skillId) =>
        SkillFormulas.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, GetAugmentationModifiers());

    public int GetHackingLevel() => GetSkillLevel(SkillIds.Hacking);

    public AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);
}
