using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Reactive.Subjects;

namespace NullByte.Core.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public void GetSaveSnapshotQuery_AfterGameplayChanges_CapturesCompleteImmutableState()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with { RandomSeed = 42 });
        var engine = TestGame.CreateEngine(setup);
        ExecuteSuccess(engine, new EarnMoneyCommand(123.45m), Actor.Terminal);
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new ApplyRuleCommand(EventRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System);
        ExecuteSuccess(engine, new WriteFileCommand("hello.txt", "hello world"), Actor.Terminal);
        ExecuteSuccess(engine, new MakeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        ExecuteSuccess(engine, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                EventRules.FirstSuccessfulHackId,
                new HackCompleted(1, "n00dles", true, 10m, 3.002, 12.5)),
            Actor.System);
        ExecuteSuccess(engine, new MarkNarrativeSeenCommand(1), Actor.Terminal);
        TestGame.RunSteps(engine, 2);
        ExecuteSuccess(engine, new SetSimulationSpeedCommand(2), Actor.Terminal);
        ExecuteSuccess(engine, new SetPausedCommand(true), Actor.Terminal);
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(TimeSpan.FromMilliseconds(100), snapshot.Clock.Elapsed);
        Assert.Equal(2d, snapshot.Clock.Speed);
        Assert.True(snapshot.Clock.IsPaused);
        Assert.Equal(42UL, snapshot.RandomState);
        Assert.Equal(123.45m, snapshot.Player.Money);
        Assert.Equal(new NullByte.Core.Gameplay.Network.ServerId("home"), snapshot.Player.HomeServerId);
        Assert.Equal(new NullByte.Core.Gameplay.Network.ServerId("n00dles"), snapshot.Player.CurrentServerId);
        Assert.Equal("notes", snapshot.Player.CurrentDirectory);
        Assert.Contains(new NullByte.Core.Gameplay.Network.ServerId("n00dles"), snapshot.Player.DiscoveredServers);
        Assert.Contains(snapshot.Servers, server => server.Hostname == "n00dles");
        Assert.Contains(
            snapshot.Files,
            file => file.ServerId == new NullByte.Core.Gameplay.Network.ServerId("n00dles") && file.Path == "notes/a.txt" && file.Content == "alpha");
        Assert.Contains(
            snapshot.Directories,
            directory => directory.ServerId == new NullByte.Core.Gameplay.Network.ServerId("n00dles") && directory.Path == "notes");
        Assert.Collection(
            snapshot.Chronicle.Entries,
            entry =>
            {
                Assert.Equal(1, entry.Id);
                Assert.Equal(GameContent.FirstScanEntryId, entry.DefinitionId);
                Assert.Equal(
                    "You have opened the door to a wider world, you can now <connect> to other servers.",
                    entry.Text);
                Assert.Equal(Lifetime.Permanent, entry.Lifetime);
                Assert.True(entry.Seen);
            },
            entry =>
            {
                Assert.Equal(2, entry.Id);
                Assert.Equal(GameContent.FirstHackEntryId, entry.DefinitionId);
                Assert.Equal("First successful breach on n00dles. Something is listening back.", entry.Text);
                Assert.Equal(Lifetime.Permanent, entry.Lifetime);
                Assert.False(entry.Seen);
            });
        Assert.Equal(3, snapshot.Chronicle.NextEntryId);
        Assert.Contains(EventRules.FirstSuccessfulHackId, snapshot.Chronicle.PermanentCompletedRules);
        Assert.Empty(snapshot.Chronicle.RunCompletedRules);
        Assert.Equal([UnlockIds.RemoteConnect], snapshot.Chronicle.PermanentUnlocks);
        Assert.Equal([UnlockIds.RemoteConnect], snapshot.Chronicle.RunUnlocks);

        var moneyAtCapture = snapshot.Player.Money;
        ExecuteSuccess(engine, new EarnMoneyCommand(100m), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("b.txt", "beta"), Actor.Terminal);

        Assert.Equal(moneyAtCapture, snapshot.Player.Money);
        Assert.DoesNotContain(snapshot.Files, file => file.Path == "notes/b.txt");
    }

    [Fact]
    public void GameEngine_FromSnapshot_RestoresPlayerNetworkFilesNarrativeAndClock()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with { RandomSeed = 42 });
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new EarnMoneyCommand(123.45m), Actor.Terminal);
        ExecuteSuccess(original, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(original, new ConnectCommand("n00dles"), Actor.Terminal);
        ExecuteSuccess(
            original,
            new ApplyRuleCommand(EventRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System);
        ExecuteSuccess(original, new MakeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(original, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        ExecuteSuccess(original, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(
            original,
            new ApplyRuleCommand(
                EventRules.FirstSuccessfulHackId,
                new HackCompleted(1, "n00dles", true, 10m, 3.002, 12.5)),
            Actor.System);
        ExecuteSuccess(original, new MarkNarrativeSeenCommand(1), Actor.Terminal);
        TestGame.RunSteps(original, 2);
        ExecuteSuccess(original, new SetSimulationSpeedCommand(2), Actor.Terminal);
        ExecuteSuccess(original, new SetPausedCommand(true), Actor.Terminal);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        Assert.Equal(original.Current.Player, restored.Current.Player);
        Assert.Equal(
            original.Current.Narrative.Entries.ToArray(),
            restored.Current.Narrative.Entries.ToArray());
        Assert.Equal(
            original.Current.Unlocks.Unlocked.ToArray(),
            restored.Current.Unlocks.Unlocked.ToArray());
        Assert.Contains(UnlockIds.RemoteConnect, restored.Current.Unlocks.Unlocked);
        Assert.Empty(restored.Current.Operations.Active);
        Assert.Equal(original.Clock, restored.Clock);

        var originalProfile = original.ExecuteQuery(new GetPlayerProfileQuery());
        var restoredProfile = restored.ExecuteQuery(new GetPlayerProfileQuery());
        Assert.Equal(originalProfile.Money, restoredProfile.Money);
        Assert.Equal(originalProfile.HomeServer, restoredProfile.HomeServer);
        Assert.Equal(originalProfile.CurrentServer, restoredProfile.CurrentServer);
        Assert.Equal(originalProfile.CurrentDirectory, restoredProfile.CurrentDirectory);
        Assert.Equal(originalProfile.HackingExperience, restoredProfile.HackingExperience);
        Assert.Equal(
            originalProfile.DiscoveredServers.ToArray(),
            restoredProfile.DiscoveredServers.ToArray());

        var restoredFile = restored.ExecuteQuery(new GetFileContentQuery("n00dles", "notes/a.txt"));
        Assert.NotNull(restoredFile);
        Assert.Equal("alpha", restoredFile.Content);

        var originalServer = original.ExecuteQuery(new GetServerDetailsQuery("n00dles"));
        var restoredServer = restored.ExecuteQuery(new GetServerDetailsQuery("n00dles"));
        Assert.NotNull(originalServer);
        Assert.NotNull(restoredServer);
        Assert.Equal(originalServer.Money, restoredServer.Money);
        Assert.Equal(originalServer.Security, restoredServer.Security);

        var restoredSnapshot = restored.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Contains(UnlockIds.RemoteConnect, restoredSnapshot.Chronicle.PermanentUnlocks);
        Assert.Contains(UnlockIds.RemoteConnect, restoredSnapshot.Chronicle.RunUnlocks);

        ExecuteSuccess(restored, new HomeCommand(), Actor.Terminal);
        var reconnected = restored.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        Assert.True(reconnected.IsSuccess);
        Assert.Equal("n00dles", reconnected.Value);
        restored.Commit();

        var repeatedScanRule = restored.ExecuteCommand(
            new ApplyRuleCommand(EventRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System);
        Assert.True(repeatedScanRule.IsSuccess);
        Assert.False(repeatedScanRule.Value);
        Assert.Empty(restored.Commit().Events);

        var repeatedRule = restored.ExecuteCommand(
            new ApplyRuleCommand(
                EventRules.FirstSuccessfulHackId,
                new HackCompleted(2, "n00dles", true, 10m, 3.002, 12.5)),
            Actor.System);
        Assert.True(repeatedRule.IsSuccess);
        Assert.False(repeatedRule.Value);
        Assert.Empty(restored.Commit().Events);
    }

    [Fact]
    public void GameEngine_FromSnapshot_RestoresDeterministicRandomContinuation()
    {
        var setup = TestGame.WithRemoteConnect(TestSetup.Starter with
        {
            RandomSeed = 123,
            Balance = TestBalance.Default with { HackTimeMultiplier = 0.0001 }
        });
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(original, new ConnectCommand("n00dles"), Actor.Terminal);
        ExecuteSuccess(original, new HackCommand(), Actor.Terminal);
        TestGame.RunSteps(original, 1);
        Assert.Contains(original.Commit().Events, gameEvent => gameEvent is HackCompleted);

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.NotEqual(setup.RandomSeed, snapshot.RandomState);
        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        ExecuteSuccess(original, new HackCommand(), Actor.Terminal);
        TestGame.RunSteps(original, 1);
        var expected = Assert.Single(original.Commit().Events.OfType<HackCompleted>());

        ExecuteSuccess(restored, new HackCommand(), Actor.Terminal);
        TestGame.RunSteps(restored, 1);
        var actual = Assert.Single(restored.Commit().Events.OfType<HackCompleted>());

        Assert.Equal(expected.Succeeded, actual.Succeeded);
        Assert.Equal(expected.MoneyStolen, actual.MoneyStolen);
        Assert.Equal(expected.SecurityAfter, actual.SecurityAfter);
        Assert.Equal(expected.ExperienceGained, actual.ExperienceGained);
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithUnsupportedVersion_ThrowsNotSupportedException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = GameSnapshot.CurrentVersion + 1 }));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithPreviousVersion_ThrowsNotSupportedException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 1 }));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithVersionEight_ThrowsNotSupportedException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 8 }));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithMissingVersion_ThrowsNotSupportedException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 0 }));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithFileBelowFilePath_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Directories = snapshot.Directories.Add(new SnapshotDirectory(new NullByte.Core.Gameplay.Network.ServerId("n00dles"), "notes/a.txt/child"))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithUnknownServer_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Servers = snapshot.Servers.Add(new SnapshotServer(new NullByte.Core.Gameplay.Network.ServerId("missing"), "missing", IsCloudServer: false, RamGb: 8d, Money: 0m, Security: 1d))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithMissingCurrentDirectory_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Player = snapshot.Player with { CurrentDirectory = "missing" }
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithInvalidClockSpeed_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Clock = snapshot.Clock with { Speed = 0d }
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithInvalidChronicleNextId_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Chronicle = snapshot.Chronicle with { NextEntryId = 1 }
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void ChronicleState_Restore_PreservesCompletedRulesAndNextEntryId()
    {
        var source = new ChronicleState();
        source.Complete(Lifetime.Permanent, "rules.source");
        source.Grant(Lifetime.Permanent, "unlocks.permanent");
        source.Grant(Lifetime.Run, "unlocks.run");
        source.AddEntry(Lifetime.Permanent, "entries.source", "Source entry.");
        var snapshot = source.Capture();

        var restored = new ChronicleState();
        restored.Restore(snapshot);
        var next = restored.AddEntry(Lifetime.Run, "entries.next", "Next entry.");

        Assert.True(restored.IsCompleted(Lifetime.Permanent, "rules.source"));
        Assert.False(restored.IsCompleted(Lifetime.Run, "rules.source"));
        Assert.True(restored.IsUnlocked("unlocks.permanent"));
        Assert.True(restored.IsUnlocked("unlocks.run"));
        Assert.False(restored.IsUnlocked("unlocks.missing"));
        Assert.Equal(2, next.Id);
        Assert.Equal(2, restored.Entries.Count);
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithMissingUnlockCollections_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with { Chronicle = snapshot.Chronicle with { PermanentUnlocks = default } }));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with { Chronicle = snapshot.Chronicle with { RunUnlocks = default } }));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithInvalidUnlockIds_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with { Chronicle = snapshot.Chronicle with { PermanentUnlocks = [" "] } }));
        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(
            snapshot with
            {
                Chronicle = snapshot.Chronicle with
                {
                    RunUnlocks = [UnlockIds.RemoteConnect, UnlockIds.RemoteConnect]
                }
            }));
    }

    [Fact]
    public async Task GameSession_WhenReplaced_SwitchesStreamsForwardsQueriesAndDisposesPrevious()
    {
        var first = new FakeGame(10m, "home");
        var second = new FakeGame(50m, "n00dles");
        using var session = new GameSession(first);
        var views = new List<decimal>();
        var events = new List<GameEvent>();
        using var viewSubscription = session.Views.Subscribe(view => views.Add(view.Player.Money));
        using var eventSubscription = session.Events.Subscribe(events.Add);

        Assert.Same(first, session.Active);
        Assert.Equal(10m, session.Current.Player.Money);
        Assert.Contains(10m, views);

        session.Replace(second);

        Assert.Same(second, session.Active);
        Assert.True(first.Disposed);
        Assert.False(second.Disposed);
        Assert.Equal(50m, session.Current.Player.Money);
        Assert.Contains(50m, views);

        second.PublishEvent(new MoneyEarned(5m, 55m, "test", Actor.System));
        Assert.Contains(events, gameEvent => gameEvent is MoneyEarned);
        Assert.Equal(50m, await session.QueryAsync(new GetMoneyQuery(), TestContext.Current.CancellationToken));
        Assert.Equal(1, second.Queries);
    }

    private static GameSnapshot CreateStatefulSnapshot()
    {
        var engine = TestGame.CreateEngine(TestGame.WithRemoteConnect(TestSetup.Starter with { RandomSeed = 42 }));
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        ExecuteSuccess(engine, new MakeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(engine, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        ExecuteSuccess(engine, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                EventRules.FirstSuccessfulHackId,
                new HackCompleted(1, "n00dles", true, 10m, 3.002, 12.5)),
            Actor.System);
        engine.Commit();
        return engine.ExecuteQuery(new GetSaveSnapshotQuery());
    }

    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    private sealed class FakeGame : IGame, IDisposable
    {
        private readonly Subject<GameView> views = new();
        private readonly Subject<GameEvent> events = new();

        public FakeGame(decimal money, string server)
        {
            Current = new GameView(
                new PlayerView(money, server, "home", string.Empty, 1, 0d),
                new OperationsView([]),
                new UnlocksView([]),
                new NarrativeView([]));
        }

        public GameView Current { get; private set; }

        public IObservable<GameView> Views => views;

        public IObservable<GameEvent> Events => events;

        public GameClock Clock { get; } = GameClock.Start;

        public bool Disposed { get; private set; }

        public int Queries { get; private set; }

        public Task<CommandResult<TResult>> SendAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CommandResult<TResult>.Success(default!));

        public Task<TResult> QueryAsync<TResult>(
            IQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            Queries++;
            if (query is GetMoneyQuery)
                return Task.FromResult((TResult)(object)Current.Player.Money);
            throw new NotSupportedException($"Unexpected query '{query.GetType().Name}'.");
        }

        public void PublishEvent(GameEvent gameEvent) => events.OnNext(gameEvent);

        public void Dispose()
        {
            Disposed = true;
            views.OnCompleted();
            events.OnCompleted();
        }
    }
}
