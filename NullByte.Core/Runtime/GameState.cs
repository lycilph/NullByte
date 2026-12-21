using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal sealed class GameState
{
    public GameState(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        Balance = setup.Balance;
        Content = setup.Content;
        Network = new NetworkState(setup);
        Player = new PlayerState(setup.HomeHostname, setup.StartingDirectory, setup.StartingHackingExperience);
        Files = new FileSystemState();
        foreach (var file in setup.Files)
            Files.WriteInitialFile(file.Hostname, file.Path, file.Content);
        if (setup.StartingDirectory.Length > 0)
            Files.CreateDirectory(setup.HomeHostname, setup.StartingDirectory);
        Operations = new OperationsState();
        Activities = new ActivityState();
        Factions = new FactionState();
        Augmentations = new AugmentationState();
        Hardware = new HardwareState();
        Progression = new ProgressionState();
        foreach (var unlockId in setup.InitialUnlocks)
            Progression.Grant(ProgressionScope.Run, unlockId);
        Random = new DeterministicRandom(setup.RandomSeed);
        FactionRules.InviteEligible(this);
    }

    public GameState(GameSetup setup, GameSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(snapshot);
        snapshot.Validate(setup);

        Balance = setup.Balance;
        Content = setup.Content;
        Network = new NetworkState(setup);
        Network.Restore(snapshot.Servers);
        Player = new PlayerState(setup.HomeHostname, setup.StartingDirectory, setup.StartingHackingExperience);
        Player.Restore(snapshot.Player);
        Files = new FileSystemState();
        Files.Restore(snapshot.Directories, snapshot.Files);
        Operations = new OperationsState();
        Activities = new ActivityState();
        Activities.Restore(snapshot.Activity);
        Factions = new FactionState();
        Factions.Restore(snapshot.Factions);
        Augmentations = new AugmentationState();
        Augmentations.Restore(snapshot.Augmentations);
        Hardware = new HardwareState();
        Hardware.Restore(snapshot.Hardware);
        Progression = new ProgressionState();
        Progression.Restore(snapshot.Progression);
        Random = new DeterministicRandom(snapshot.RandomState);
        Speed = snapshot.Clock.Speed;
        IsPaused = snapshot.Clock.IsPaused;
    }

    public BalanceConfig Balance { get; }

    public GameContent Content { get; }

    public NetworkState Network { get; }

    public PlayerState Player { get; }

    public FileSystemState Files { get; }

    public OperationsState Operations { get; }

    public ActivityState Activities { get; }

    public FactionState Factions { get; }

    public AugmentationState Augmentations { get; }

    public HardwareState Hardware { get; }

    public ProgressionState Progression { get; }

    public DeterministicRandom Random { get; }

    public double Speed { get; set; } = 1d;

    public bool IsPaused { get; set; }

    public AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);

    public int GetHackingLevel() =>
        Player.GetHackingLevel(Balance, GetAugmentationModifiers().Get(AugmentationModifier.HackingSkill));

    public GameSnapshot CaptureSnapshot(TimeSpan elapsed) => new()
    {
        Version = GameSnapshot.CurrentVersion,
        Clock = new SnapshotClock(elapsed, Speed, IsPaused),
        RandomState = Random.State,
        Player = Player.Capture(),
        Servers = Network.Capture(),
        Files = Files.CaptureFiles(),
        Directories = Files.CaptureDirectories(),
        Activity = Activities.Capture(),
        Factions = Factions.Capture(Content),
        Augmentations = Augmentations.Capture(),
        Hardware = Hardware.Capture(),
        Progression = Progression.Capture()
    };
}
