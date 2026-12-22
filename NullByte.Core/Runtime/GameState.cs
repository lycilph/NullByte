using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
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
        Companies = new CompanyState();
        Factions = new FactionState();
        Augmentations = new AugmentationState();
        Hardware = new HardwareState();
        Programs = new ProgramState();
        Progression = new ProgressionState();
        foreach (var unlockId in setup.InitialUnlocks)
            Progression.Grant(ProgressionScope.Run, unlockId);
        Random = new DeterministicRandom(setup.RandomSeed);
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

    public CompanyState Companies { get; }

    public FactionState Factions { get; }

    public AugmentationState Augmentations { get; }

    public HardwareState Hardware { get; }

    public ProgramState Programs { get; }

    public ProgressionState Progression { get; }

    public DeterministicRandom Random { get; }

    public double Speed { get; set; } = 1d;

    public bool IsPaused { get; set; }

    public AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);

    public int GetSkillLevel(string skillId) =>
        GetSkillLevel(skillId, GetAugmentationModifiers());

    public int GetSkillLevel(string skillId, AugmentationModifiers modifiers) =>
        SkillRules.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, modifiers);

    public int GetHackingLevel() => GetSkillLevel(SkillIds.Hacking);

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
        Companies = Companies.Capture(Content),
        Factions = Factions.Capture(Content),
        Augmentations = Augmentations.Capture(),
        Hardware = Hardware.Capture(),
        Programs = Programs.Capture(),
        Progression = Progression.Capture()
    };
}
