using System.Diagnostics;
using NullByte.Core.Content;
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
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

[DebuggerDisplay("Mode = {Mode}, paused = {IsPaused}, speed = {Speed}")]
internal sealed class GameState
{
    public GameState(GameSetup setup, TimeProvider? timeProvider = null)
        : this(setup, setup?.Mode ?? GameMode.Tutorial, timeProvider)
    {
    }

    public GameState(GameSetup setup, GameMode mode, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (!Enum.IsDefined(mode))
            throw new ArgumentException($"Unknown progression mode '{mode}'.", nameof(mode));

        Mode = mode;
        Balance = setup.Balance;
        Content = setup.Content;
        Network = new NetworkState(setup);
        Player = new PlayerState(
            setup.HomeServerId,
            setup.StartingDirectory,
            setup.StartingHackingExperience,
            setup.Balance.StartingMoney);
        Files = new FileSystemState(timeProvider);
        foreach (var file in setup.Files)
            Files.WriteInitialFile(file.ServerId, file.Path, file.Content);
        if (setup.StartingDirectory.Length > 0)
            Files.CreateDirectory(setup.HomeServerId, setup.StartingDirectory);
        Operations = new OperationsState();
        Activities = new ActivityState();
        Companies = new CompanyState();
        Factions = new FactionState();
        Augmentations = new AugmentationState();
        Hardware = new HardwareState();
        Programs = new ProgramState();
        Botnet = new BotnetState();
        Chronicle = new ChronicleState();
        Scripts = new ScriptState();
        foreach (var unlockId in setup.InitialUnlocks)
            Chronicle.Grant(Lifetime.Run, unlockId);
        Random = new DeterministicRandom(setup.RandomSeed);
    }

    public GameState(GameSetup setup, GameSnapshot snapshot, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(snapshot);
        var pendingScriptRestarts = snapshot.Validate(setup);

        Mode = snapshot.Mode;
        Balance = setup.Balance;
        Content = setup.Content;
        Network = new NetworkState(setup);
        Network.Restore(snapshot.Servers);
        Player = new PlayerState(setup.HomeServerId, setup.StartingDirectory, setup.StartingHackingExperience);
        Player.Restore(snapshot.Player);
        Files = new FileSystemState(timeProvider);
        Files.Restore(snapshot.Directories, snapshot.Files);
        Operations = new OperationsState();
        Activities = new ActivityState();
        Activities.Restore(snapshot.Activity);
        Companies = new CompanyState();
        Companies.Restore(snapshot.Companies);
        Factions = new FactionState();
        Factions.Restore(snapshot.Factions);
        Augmentations = new AugmentationState();
        Augmentations.Restore(snapshot.Augmentations);
        Hardware = new HardwareState();
        Hardware.Restore(snapshot.Hardware);
        Programs = new ProgramState();
        Programs.Restore(snapshot.Programs);
        Botnet = new BotnetState();
        Botnet.Restore(snapshot.Botnet);
        Chronicle = new ChronicleState();
        Chronicle.Restore(snapshot.Chronicle);
        Scripts = new ScriptState();
        Scripts.AddPendingRestarts(pendingScriptRestarts);
        Random = new DeterministicRandom(snapshot.RandomState);
        Speed = snapshot.Clock.Speed;
        IsPaused = snapshot.Clock.IsPaused;
    }

    public GameMode Mode { get; }

    public BalanceConfig Balance { get; }

    public GameContent Content { get; }

    public NetworkState Network { get; }

    public PlayerState Player { get; }

    public FileSystemState Files { get; }

    public OperationsState Operations { get; }

    public ActivityState Activities { get; }

    public CompanyState Companies { get; }

    public FactionState Factions { get; }

    public AugmentationState Augmentations { get; }

    public HardwareState Hardware { get; }

    public ProgramState Programs { get; }

    public BotnetState Botnet { get; }

    public ChronicleState Chronicle { get; }

    public ScriptState Scripts { get; }

    public DeterministicRandom Random { get; }

    public double Speed { get; set; } = 1d;

    public bool IsPaused { get; set; }

    public AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);

    public int GetSkillLevel(string skillId) =>
        GetSkillLevel(skillId, GetAugmentationModifiers());

    public int GetSkillLevel(string skillId, AugmentationModifiers modifiers) =>
        SkillFormulas.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, modifiers);

    public GameSnapshot CaptureSnapshot(TimeSpan elapsed) => new()
    {
        Version = GameSnapshot.CurrentVersion,
        Mode = Mode,
        Clock = new SnapshotClock(elapsed, Speed, IsPaused),
        RandomState = Random.State,
        Player = Player.Capture(),
        Servers = Network.Capture(),
        Files = Files.CaptureFiles(),
        Directories = Files.CaptureDirectories(),
        Activity = Activities.Capture(),
        Companies = Companies.Capture(Content),
        Factions = Factions.Capture(Content),
        Augmentations = Augmentations.Capture(),
        Hardware = Hardware.Capture(),
        Programs = Programs.Capture(),
        Botnet = Botnet.Capture(),
        Chronicle = Chronicle.Capture(),
        Scripts = Scripts.CapturePersistableProcesses()
    };
}
