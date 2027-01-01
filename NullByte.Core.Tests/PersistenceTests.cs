using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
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
        var setup = TestGame.ResolveSetup(TestSetup.Starter with { RandomSeed = 42 });
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(123.45m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("hello.txt", "hello world"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new MakeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System);
        TestGame.ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                TestRuleIds.HardwarePurchasedId,
                new HardwarePurchased(
                    GameContent.KestrelIxHardwareId,
                    250_000m,
                    NullByte.Core.Gameplay.Hardware.HardwareOwnershipScope.Permanent)),
            Actor.System);
        TestGame.ExecuteSuccess(engine, new MarkNarrativeSeenCommand(1), Actor.Terminal);
        TestGame.RunSteps(engine, 2);
        TestGame.ExecuteSuccess(engine, new SetSimulationSpeedCommand(2), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new SetPausedCommand(true), Actor.Terminal);
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(TimeSpan.FromMilliseconds(100), snapshot.Clock.Elapsed);
        Assert.Equal(2d, snapshot.Clock.Speed);
        Assert.True(snapshot.Clock.IsPaused);
        Assert.Equal(42UL, snapshot.RandomState);
        Assert.Equal(123.45m, snapshot.Player.Money);
        Assert.Equal(TestSetup.HomeId, snapshot.Player.HomeServerId);
        Assert.Equal(TestSetup.N00dlesId, snapshot.Player.CurrentServerId);
        Assert.Equal("notes", snapshot.Player.CurrentDirectory);
        Assert.Contains(TestSetup.N00dlesId, snapshot.Player.DiscoveredServers);
        Assert.Contains(snapshot.Servers, server => server.Hostname == "n00dles");
        Assert.Contains(
            snapshot.Files,
            file => file.ServerId == TestSetup.N00dlesId && file.Path == "notes/a.txt" && file.Content == "alpha");
        Assert.Contains(
            snapshot.Directories,
            directory => directory.ServerId == TestSetup.N00dlesId && directory.Path == "notes");
        Assert.Collection(
            snapshot.Chronicle.Entries,
            entry =>
            {
                Assert.Equal(1, entry.Id);
                Assert.Equal(GameContent.HardwareAdvertEntryId, entry.DefinitionId);
                Assert.Equal(
                    "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>.",
                    entry.Text);
                Assert.Equal(Lifetime.Permanent, entry.Lifetime);
                Assert.True(entry.Seen);
            },
            entry =>
            {
                Assert.Equal(2, entry.Id);
                Assert.Equal(GameContent.HardwarePurchasedEntryId, entry.DefinitionId);
                Assert.Equal(
                    "With the new hardware, you can now change the UI interface with <interface>.",
                    entry.Text);
                Assert.Equal(Lifetime.Permanent, entry.Lifetime);
                Assert.False(entry.Seen);
            });
        Assert.Equal(3, snapshot.Chronicle.NextEntryId);
        Assert.Contains(TestRuleIds.ReadHardwareAdvertId, snapshot.Chronicle.PermanentCompletedRules);
        Assert.Contains(TestRuleIds.HardwarePurchasedId, snapshot.Chronicle.PermanentCompletedRules);
        Assert.Empty(snapshot.Chronicle.RunCompletedRules);
        Assert.Equal([UnlockIds.HardwareCommand], snapshot.Chronicle.PermanentUnlocks);
        Assert.Contains(UnlockIds.HardwareCommand, snapshot.Chronicle.RunUnlocks);

        var moneyAtCapture = snapshot.Player.Money;
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(100m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("b.txt", "beta"), Actor.Terminal);

        Assert.Equal(moneyAtCapture, snapshot.Player.Money);
        Assert.DoesNotContain(snapshot.Files, file => file.Path == "notes/b.txt");
    }

    [Fact]
    public void GameEngine_FromSnapshot_RestoresPlayerNetworkFilesNarrativeAndClock()
    {
        var setup = TestGame.ResolveSetup(TestSetup.Starter with { RandomSeed = 42 });
        var original = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(original, new EarnMoneyCommand(123.45m), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new MakeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(
            original,
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System);
        TestGame.ExecuteSuccess(original, new MarkNarrativeSeenCommand(1), Actor.Terminal);
        TestGame.RunSteps(original, 2);
        TestGame.ExecuteSuccess(original, new SetSimulationSpeedCommand(2), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new SetPausedCommand(true), Actor.Terminal);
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
        Assert.Contains(UnlockIds.HardwareCommand, restored.Current.Unlocks.Unlocked);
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
        Assert.Contains(UnlockIds.HardwareCommand, restoredSnapshot.Chronicle.PermanentUnlocks);
        Assert.Contains(UnlockIds.HardwareCommand, restoredSnapshot.Chronicle.RunUnlocks);

        TestGame.ExecuteSuccess(restored, new HomeCommand(), Actor.Terminal);
        var reconnected = restored.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        Assert.True(reconnected.IsSuccess);
        Assert.Equal("n00dles", reconnected.Value);
        restored.Commit();

        var repeatedRule = restored.ExecuteCommand(
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System);
        Assert.True(repeatedRule.IsSuccess);
        Assert.False(repeatedRule.Value);
        Assert.Empty(restored.Commit().Events);
    }

    [Fact]
    public void GameEngine_FromSnapshot_RestoresDeterministicRandomContinuation()
    {
        var setup = TestGame.ResolveSetup(TestSetup.Starter with
        {
            RandomSeed = 123,
            Balance = TestBalance.Default with { HackTimeMultiplier = 0.0001 }
        });
        var original = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(original, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new HackCommand(), Actor.Terminal);
        TestGame.RunSteps(original, 1);
        Assert.Contains(original.Commit().Events, gameEvent => gameEvent is HackCompleted);

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.NotEqual(setup.RandomSeed, snapshot.RandomState);
        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        TestGame.ExecuteSuccess(original, new HackCommand(), Actor.Terminal);
        TestGame.RunSteps(original, 1);
        var expected = Assert.Single(original.Commit().Events.OfType<HackCompleted>());

        TestGame.ExecuteSuccess(restored, new HackCommand(), Actor.Terminal);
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
            Directories = snapshot.Directories.Add(new SnapshotDirectory(TestSetup.N00dlesId, "notes/a.txt/child"))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithUnknownServer_ThrowsArgumentException()
    {
        var snapshot = CreateStatefulSnapshot();
        var invalid = snapshot with
        {
            Servers = snapshot.Servers.Add(new SnapshotServer(TestSetup.MissingId, "missing", IsCloudServer: false, RamGb: 8d, Money: 0m, Security: 1d))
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
                    RunUnlocks = [UnlockIds.PlayerInspect, UnlockIds.PlayerInspect]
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

        first.PublishEvent(new MoneyEarned(1m, 11m, "old game", Actor.System));
        Assert.Empty(events);
        second.PublishEvent(new MoneyEarned(5m, 55m, "test", Actor.System));
        Assert.Contains(events, gameEvent => gameEvent is MoneyEarned);
        Assert.Equal(50m, await session.QueryAsync(new GetMoneyQuery(), TestContext.Current.CancellationToken));
        Assert.Equal(1, second.Queries);
    }

    private static GameSnapshot CreateStatefulSnapshot()
    {
        var engine = TestGame.CreateEngine(TestGame.ResolveSetup(TestSetup.Starter with { RandomSeed = 42 }));
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new MakeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ChangeDirectoryCommand("notes"), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System);
        engine.Commit();
        return engine.ExecuteQuery(new GetSaveSnapshotQuery());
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
