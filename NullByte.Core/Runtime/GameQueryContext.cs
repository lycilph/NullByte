using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal sealed class GameQueryContext(GameState state, GameSetup setup, TimeSpan elapsed) : IGameQueryContext
{
    public GameSetup Setup { get; } = setup;

    public GameClock Clock => new(elapsed, state.Speed, state.IsPaused);

    public ProgressionMode Mode => state.Mode;

    public IPlayerStateView Player => state.Player;

    public INetworkStateView Network => state.Network;

    public IFileSystemStateView Files => state.Files;

    public ICompanyStateView Companies => state.Companies;

    public IFactionStateView Factions => state.Factions;

    public IAugmentationStateView Augmentations => state.Augmentations;

    public IHardwareStateView Hardware => state.Hardware;

    public IProgramStateView Programs => state.Programs;

    public IBotnetStateView Botnet => state.Botnet;

    public IChronicleStateView Chronicle => state.Chronicle;

    public GameSnapshot CaptureSnapshot() => state.CaptureSnapshot(elapsed);
}
