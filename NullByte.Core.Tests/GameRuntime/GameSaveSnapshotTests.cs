using NullByte.Core.GameRuntime;
using NullByte.Core.Narrative;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Facts;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Simulation;
using NullByte.Domain.Narrative;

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

        var dialogueHistory = new DialogueHistoryState(
            completedEntryIds: ["topic.saved"],
            committedChoices: [new DialogueChoiceSet("topic.saved", ["reply.finish"])],
            pendingSceneIds: ["scene.pending"]);
        var state = new GameState(player, network, createdAt, fileSystem, botnet, dialogueHistory: dialogueHistory);
        var clockState = new GameClockRestoreState(
            TimeSpan.FromSeconds(10),
            TimeSpan.FromMilliseconds(25),
            200,
            2);

        var deliverySnapshot = new NarrativeDeliveryQueueSnapshot(
            [new NarrativeDelivery("permanent:event.saved", "event.saved", "act-1", "system", "Saved notice", NarrativeDeliveryScope.Permanent, 1)],
            ["permanent:event.acknowledged"]);
        var snapshot = GameSaveSnapshotFactory.Create(state, clockState, 987654321UL, deliverySnapshot);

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
        Assert.False(snapshot.HasResolvedHackAttempt);
        Assert.Equal(["topic.saved"], snapshot.CompletedDialogueEntryIds);
        var capturedChoiceSet = Assert.Single(snapshot.CommittedDialogueChoices);
        Assert.Equal("topic.saved", capturedChoiceSet.EntryId);
        Assert.Equal(["reply.finish"], capturedChoiceSet.ReplyIds.ToArray());
        Assert.Equal(["scene.pending"], snapshot.PendingDialogueSceneIds);
        Assert.Equal("permanent:event.saved", Assert.Single(snapshot.PendingNarrativeDeliveries).Id);
        Assert.Equal(["permanent:event.acknowledged"], snapshot.AcknowledgedNarrativeDeliveryIds);
    }

    [Fact]
    public async Task CaptureSaveSnapshot_DuringSimulationStep_WaitsForMatchingPublicationBoundary()
    {
        var simulation = new BlockingSimulation();
        var game = CreateGame(simulation, fixedStepDuration: TimeSpan.FromMilliseconds(20));

        try
        {
            await simulation.Started.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            game.Clock.SetSpeedMultiplier(0);
            var captureTask = game.CaptureSaveSnapshotAsync(
                TestContentIdentity.Id,
                TestContentIdentity.Version,
                TestContext.Current.CancellationToken);

            Assert.False(captureTask.IsCompleted);

            simulation.Release.Set();
            var snapshot = await captureTask.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(1m, snapshot.PlayerMoney);
            Assert.Equal(TimeSpan.FromMilliseconds(20), snapshot.SimulationTime);
            Assert.Equal(1L, snapshot.SimulationTick);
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

            var snapshot = await game.CaptureSaveSnapshotAsync(
                TestContentIdentity.Id,
                TestContentIdentity.Version,
                TestContext.Current.CancellationToken);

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
            simulation, activityCatalog: ActivityCatalog.Empty);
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
