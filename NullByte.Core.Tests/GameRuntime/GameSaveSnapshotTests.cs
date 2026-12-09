using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Botnets;
using NullByte.Domain.Facts;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Simulation;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSaveSnapshotTests
{
    [Fact]
    public void Create_FromAuthoritativeState_PreservesCompleteDurableState()
    {
        var createdAt = DateTimeOffset.Parse("2026-12-01T00:00:00Z");
        var home = new Server(
            new ServerId(Guid.Parse("00000000-0000-0000-0000-000000000001")),
            "home",
            10m,
            100m,
            1,
            1,
            16,
            hasRootAccess: true,
            baseDifficulty: 0.5,
            requiredHackingLevel: 1,
            growthParameter: 40,
            hasBackdoor: true);
        var remote = new Server(
            new ServerId(Guid.Parse("00000000-0000-0000-0000-000000000002")),
            "remote",
            20m,
            200m,
            2,
            3,
            8,
            hasRootAccess: false,
            baseDifficulty: 1.5,
            requiredHackingLevel: 5,
            growthParameter: 60);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        network.Connect(home.Id, remote.Id);

        var player = new Player(123.45m, home.Id);
        player.DiscoverServer(remote.Id);
        player.ConnectToServer(remote.Id);
        player.Skills.AddExperience(SkillKind.Hacking, 42.5);

        var fileSystem = new VirtualFileSystem();
        fileSystem.CreateDirectory(home.Id, "empty");
        fileSystem.WriteFile(remote.Id, "scripts/tool.cs", "Print(1);");
        fileSystem.TryGetFileTimes(remote.Id, "scripts/tool.cs", out var fileTimes);

        var botnet = new Botnet();
        botnet.AddNode();
        botnet.UpgradeNode(0, BotnetUpgradeKind.Ram);
        botnet.RecordEarnings(12.5);

        var state = new GameState(player, network, createdAt, fileSystem, botnet);
        var clockState = new GameClockRestoreState(
            TimeSpan.FromSeconds(10),
            TimeSpan.FromMilliseconds(25),
            200,
            2);

        var snapshot = GameSaveSnapshotFactory.Create(state, clockState, 987654321UL);

        Assert.Equal(createdAt, snapshot.GameCreatedAt);
        Assert.Equal(123.45m, snapshot.PlayerMoney);
        Assert.Equal(home.Id.Value, snapshot.HomeServerId);
        Assert.Equal(remote.Id.Value, snapshot.CurrentServerId);
        Assert.Equal(new[] { home.Id.Value, remote.Id.Value }, snapshot.DiscoveredServerIds);
        Assert.Equal(42.5, snapshot.PlayerSkillExperience[nameof(SkillKind.Hacking)]);
        Assert.Equal(2, snapshot.Servers.Length);
        Assert.Contains(snapshot.Servers, server =>
            server.Id == remote.Id.Value &&
            server.BaseDifficulty == 1.5 &&
            server.RequiredHackingLevel == 5 &&
            server.GrowthParameter == 60);
        Assert.Single(snapshot.Connections);
        Assert.Equal(home.Id.Value, snapshot.Connections[0].First);
        Assert.Equal(remote.Id.Value, snapshot.Connections[0].Second);
        var file = Assert.Single(snapshot.Files);
        Assert.Equal(remote.Id.Value, file.ServerId);
        Assert.Equal("scripts/tool.cs", file.Path);
        Assert.Equal("Print(1);", file.Content);
        Assert.Equal(fileTimes.Created, file.Created);
        Assert.Equal(fileTimes.Modified, file.Modified);
        Assert.Contains(snapshot.Directories, directory =>
            directory.ServerId == home.Id.Value && directory.Path == "empty");
        Assert.Contains(snapshot.Directories, directory =>
            directory.ServerId == remote.Id.Value && directory.Path == "scripts");
        Assert.Equal(12.5, snapshot.BotnetTotalEarned);
        var node = Assert.Single(snapshot.BotnetNodes);
        Assert.Equal(1, node.Level);
        Assert.Equal(2, node.Ram);
        Assert.Equal(1, node.Cores);
        Assert.Equal(TimeSpan.FromSeconds(10), snapshot.SimulationTime);
        Assert.Equal(TimeSpan.FromMilliseconds(25), snapshot.AccumulatedTime);
        Assert.Equal(200, snapshot.SimulationTick);
        Assert.Equal(2, snapshot.SpeedMultiplier);
        Assert.Equal(987654321UL, snapshot.RandomState);
    }

    [Fact]
    public async Task CaptureSaveSnapshot_DuringSimulationStep_KeepsPublishedStateAndPendingTimeTogether()
    {
        var simulation = new BlockingSimulation();
        var game = CreateGame(simulation, fixedStepDuration: TimeSpan.FromMilliseconds(20));

        try
        {
            await simulation.Started.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            // Freeze further elapsed-time accumulation while the first step is held open.
            game.Clock.SetSpeedMultiplier(0);
            var inProgressSnapshot = game.CaptureSaveSnapshot(
                TestContentIdentity.Id,
                TestContentIdentity.Version);

            Assert.Equal(0m, inProgressSnapshot.PlayerMoney);
            Assert.Equal(TimeSpan.Zero, inProgressSnapshot.SimulationTime);
            Assert.Equal(0L, inProgressSnapshot.SimulationTick);
            Assert.True(inProgressSnapshot.AccumulatedTime >= TimeSpan.FromMilliseconds(20));

            simulation.Release.Set();
            await WaitForPublishedMoneyAsync(game, 1m);

            var publishedSnapshot = game.CaptureSaveSnapshot(
                TestContentIdentity.Id,
                TestContentIdentity.Version);

            Assert.Equal(1m, publishedSnapshot.PlayerMoney);
            Assert.Equal(TimeSpan.FromMilliseconds(20), publishedSnapshot.SimulationTime);
            Assert.Equal(1L, publishedSnapshot.SimulationTick);
        }
        finally
        {
            simulation.Release.Set();
            await game.DisposeAsync();
        }
    }

    [Fact]
    public async Task CaptureSaveSnapshot_BetweenTicks_PreservesAccumulatedTimeAndCurrentSpeed()
    {
        var timeProvider = new ManualTimeProvider();
        var game = CreateGame(
            new NoOpSimulation(),
            fixedStepDuration: TimeSpan.FromSeconds(1),
            timeProvider);

        try
        {
            game.Clock.Pause();
            game.Clock.SetSpeedMultiplier(0.5);
            game.Clock.Resume();

            timeProvider.Advance(TimeSpan.FromMilliseconds(100));
            // SetSpeedMultiplier samples elapsed time using the previous speed.
            game.Clock.SetSpeedMultiplier(2);

            var snapshot = game.CaptureSaveSnapshot(
                TestContentIdentity.Id,
                TestContentIdentity.Version);

            Assert.Equal(TimeSpan.Zero, snapshot.SimulationTime);
            Assert.Equal(0L, snapshot.SimulationTick);
            Assert.Equal(TimeSpan.FromMilliseconds(50), snapshot.AccumulatedTime);
            Assert.Equal(2d, snapshot.SpeedMultiplier);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private static Game CreateGame(
        IGameSimulation simulation,
        TimeSpan fixedStepDuration,
        TimeProvider? timeProvider = null)
    {
        var state = new GameState(
            new Player(0),
            new Network(),
            DateTimeOffset.Parse("2026-12-01T00:00:00Z"));

        return new Game(
            state,
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: fixedStepDuration,
                timeProvider: timeProvider),
            simulation);
    }

    private static async Task WaitForPublishedMoneyAsync(Game game, decimal expectedMoney)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.PlayerMoney < expectedMoney)
            await Task.Delay(1, timeout.Token);
    }

    private sealed class BlockingSimulation : IGameSimulation
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ManualResetEventSlim Release { get; } = new();

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            state.Player.AddMoney(1m);
            Started.TrySetResult();

            if (!Release.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The test did not release the simulation step.");

            return [];
        }
    }

    private sealed class NoOpSimulation : IGameSimulation
    {
        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime) => [];
    }
}
