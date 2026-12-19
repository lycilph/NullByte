using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;

namespace NullByte.Core.Runtime;

internal sealed class GameState
{
    public GameState(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        Balance = setup.Balance;
        Network = new NetworkState(setup);
        Player = new PlayerState(setup.HomeHostname, setup.StartingDirectory, setup.StartingHackingExperience);
        Files = new FileSystemState();
        foreach (var file in setup.Files)
            Files.WriteInitialFile(file.Hostname, file.Path, file.Content);
        if (setup.StartingDirectory.Length > 0)
            Files.CreateDirectory(setup.HomeHostname, setup.StartingDirectory);
        Operations = new OperationsState();
        Random = new DeterministicRandom(setup.RandomSeed);
    }

    public BalanceConfig Balance { get; }

    public NetworkState Network { get; }

    public PlayerState Player { get; }

    public FileSystemState Files { get; }

    public OperationsState Operations { get; }

    public DeterministicRandom Random { get; }

    public double Speed { get; set; } = 1d;

    public bool IsPaused { get; set; }
}
