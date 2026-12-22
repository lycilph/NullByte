using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace NullByte.Core.Tests;

public sealed class NarrativeTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void ExecuteCommand_ApplyFirstSuccessfulHackRule_AddsEntryAndEmitsEvents()
    {
        var engine = TestGame.CreateEngine();
        var triggering = SuccessfulHack("n00dles");

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstSuccessfulHackId, triggering),
            Actor.System);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);

        var publication = engine.Commit();
        var entry = Assert.Single(publication.View.Narrative.Entries);
        Assert.Equal(1, entry.EntryId);
        Assert.Equal(GameContent.FirstHackEntryId, entry.DefinitionId);
        Assert.Equal("First successful breach on n00dles. Something is listening back.", entry.Text);
        Assert.Equal(ProgressionScope.Permanent, entry.Scope);
        Assert.False(entry.Seen);

        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var applied = Assert.IsType<RuleApplied>(gameEvent);
                Assert.Equal(ProgressionRules.FirstSuccessfulHackId, applied.RuleId);
                Assert.Equal(ProgressionScope.Permanent, applied.Scope);
            },
            gameEvent =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(gameEvent);
                Assert.Equal(1, added.EntryId);
                Assert.Equal(GameContent.FirstHackEntryId, added.DefinitionId);
                Assert.Equal(entry.Text, added.Text);
                Assert.Equal(ProgressionScope.Permanent, added.Scope);
            });
    }

    [Fact]
    public void ExecuteCommand_ApplyCompletedRule_IsSuccessfulNoOp()
    {
        var engine = TestGame.CreateEngine();
        ExecuteApplyRule(engine, SuccessfulHack("n00dles"));

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstSuccessfulHackId, SuccessfulHack("kiosk-04")),
            Actor.System);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        var entry = Assert.Single(publication.View.Narrative.Entries);
        Assert.Equal("First successful breach on n00dles. Something is listening back.", entry.Text);
    }

    [Fact]
    public void ExecuteCommand_ApplyUnknownRule_IsRejectedWithoutMutationOrEvent()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand("rules.unknown", SuccessfulHack("n00dles")),
            Actor.System);

        Assert.False(result.IsSuccess);
        Assert.Equal("rule-not-found", result.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
    }

    [Fact]
    public void ExecuteCommand_ApplyRuleWithMissingContent_IsRejectedAndNotCompleted()
    {
        var setup = GameSetup.Starter with { Content = new GameContent() };
        var engine = TestGame.CreateEngine(setup);
        var command = new ApplyRuleCommand(ProgressionRules.FirstSuccessfulHackId, SuccessfulHack("n00dles"));

        var first = engine.ExecuteCommand(command, Actor.System);
        var second = engine.ExecuteCommand(command, Actor.System);

        Assert.False(first.IsSuccess);
        Assert.Equal("narrative-entry-not-found", first.RejectionCode);
        Assert.False(second.IsSuccess);
        Assert.Equal("narrative-entry-not-found", second.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
    }

    [Fact]
    public void ExecuteCommand_ApplyRuleTemplateWithUnknownToken_PreservesTokenAndRendersHostname()
    {
        var setup = GameSetup.Starter with
        {
            Content = new GameContent
            {
                NarrativeEntries =
                [
                    new NarrativeEntryDefinition(
                        GameContent.FirstHackEntryId,
                        "Breach {Unknown} on {TargetHostname}.")
                ]
            }
        };
        var engine = TestGame.CreateEngine(setup);

        ExecuteApplyRule(engine, SuccessfulHack("n00dles"));

        var publication = engine.Commit();
        var entry = Assert.Single(publication.View.Narrative.Entries);
        Assert.Equal("Breach {Unknown} on n00dles.", entry.Text);
    }

    [Fact]
    public void GameSetup_DuplicateNarrativeEntryIds_Throws()
    {
        var setup = GameSetup.Starter with
        {
            Content = new GameContent
            {
                NarrativeEntries =
                [
                    new NarrativeEntryDefinition("entries.duplicate", "first"),
                    new NarrativeEntryDefinition("entries.duplicate", "second")
                ]
            }
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(setup));
    }

    [Fact]
    public void ExecuteCommand_MarkNarrativeSeen_MarksEntryAndIsIdempotent()
    {
        var engine = TestGame.CreateEngine();
        ExecuteApplyRule(engine, SuccessfulHack("n00dles"));

        var marked = engine.ExecuteCommand(new MarkNarrativeSeenCommand(1), Actor.Terminal);
        var publication = engine.Commit();
        var again = engine.ExecuteCommand(new MarkNarrativeSeenCommand(1), Actor.Terminal);
        var secondPublication = engine.Commit();

        Assert.True(marked.IsSuccess);
        Assert.True(marked.Value);
        Assert.Empty(publication.Events);
        Assert.True(Assert.Single(publication.View.Narrative.Entries).Seen);
        Assert.True(again.IsSuccess);
        Assert.Empty(secondPublication.Events);
        Assert.True(Assert.Single(secondPublication.View.Narrative.Entries).Seen);
    }

    [Fact]
    public void ExecuteCommand_MarkNarrativeSeen_MissingEntry_IsRejectedWithoutMutation()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new MarkNarrativeSeenCommand(42), Actor.Terminal);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("narrative-entry-not-found", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
    }

    [Fact]
    public void ProgressionState_ScopeCompletionsAndEntries_AreIndependent()
    {
        var state = new ProgressionState();
        state.Complete(ProgressionScope.Run, "rules.shared");
        var runEntry = state.AddEntry(ProgressionScope.Run, "entries.run", "Run entry.");
        var permanentEntry = state.AddEntry(ProgressionScope.Permanent, "entries.permanent", "Permanent entry.");

        Assert.True(state.IsCompleted(ProgressionScope.Run, "rules.shared"));
        Assert.False(state.IsCompleted(ProgressionScope.Permanent, "rules.shared"));
        Assert.Equal(1, runEntry.Id);
        Assert.Equal(2, permanentEntry.Id);
        Assert.Collection(
            state.Entries,
            entry => Assert.Same(runEntry, entry),
            entry => Assert.Same(permanentEntry, entry));
        Assert.Equal(ProgressionScope.Run, runEntry.Scope);
        Assert.Equal(ProgressionScope.Permanent, permanentEntry.Scope);
    }

    [Fact]
    public void ProgressionRuleService_OnMatchingEvent_SubmitsOneSystemCommandPerMatchingRule()
    {
        var game = new RecordingGame();
        var matchingOne = new ProgressionRule(
            "rules.one",
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is SkillLevelGained,
            null,
            []);
        var matchingTwo = new ProgressionRule(
            "rules.two",
            ProgressionScope.Run,
            static gameEvent => gameEvent is SkillLevelGained,
            null,
            []);
        var nonMatching = new ProgressionRule(
            "rules.three",
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is HackCompleted,
            null,
            []);
        using var service = new ProgressionRuleService(game, [matchingOne, matchingTwo, nonMatching]);
        var triggering = new SkillLevelGained("hacking", 1, 2);

        game.Publish(triggering);

        Assert.Equal(2, game.Sent.Count);
        Assert.Collection(
            game.Sent,
            item =>
            {
                var command = Assert.IsType<ApplyRuleCommand>(item.Command);
                Assert.Equal("rules.one", command.RuleId);
                Assert.Same(triggering, command.TriggeringEvent);
                Assert.Equal(Actor.System, item.Actor);
            },
            item =>
            {
                var command = Assert.IsType<ApplyRuleCommand>(item.Command);
                Assert.Equal("rules.two", command.RuleId);
                Assert.Same(triggering, command.TriggeringEvent);
                Assert.Equal(Actor.System, item.Actor);
            });
    }

    [Fact]
    public void ProgressionRuleService_DefaultRulesSubmitForSuccessfulHackOnly()
    {
        var game = new RecordingGame();
        using var service = new ProgressionRuleService(game);
        var failedHack = new HackCompleted(1, "n00dles", false, 0m, 3d, 1d);

        game.Publish(failedHack);
        Assert.Empty(game.Sent);

        var successfulHack = SuccessfulHack("n00dles");
        game.Publish(successfulHack);

        Assert.Collection(
            game.Sent,
            sent =>
            {
                var command = Assert.IsType<ApplyRuleCommand>(sent.Command);
                Assert.Equal(ProgressionRules.FirstSuccessfulHackId, command.RuleId);
                Assert.Same(successfulHack, command.TriggeringEvent);
                Assert.Equal(Actor.System, sent.Actor);
            },
            sent =>
            {
                var command = Assert.IsType<ApplyRuleCommand>(sent.Command);
                Assert.Equal(ProgressionRules.EvaluateFactionInvitationsId, command.RuleId);
                Assert.Same(successfulHack, command.TriggeringEvent);
                Assert.Equal(Actor.System, sent.Actor);
            });
    }

    [Fact]
    public void ProgressionRuleService_DefaultRulesSubmitFirstScanForServersDiscovered()
    {
        var game = new RecordingGame();
        using var service = new ProgressionRuleService(game);
        var triggering = new ServersDiscovered(["n00dles"]);

        game.Publish(triggering);

        var sent = Assert.Single(game.Sent);
        var command = Assert.IsType<ApplyRuleCommand>(sent.Command);
        Assert.Equal(ProgressionRules.FirstScanId, command.RuleId);
        Assert.Same(triggering, command.TriggeringEvent);
        Assert.Equal(Actor.System, sent.Actor);
    }

    [Fact]
    public void ProgressionRuleService_DefaultRulesSubmitReadHardwareAdvertForMatchingFileRead()
    {
        var game = new RecordingGame();
        using var service = new ProgressionRuleService(game);
        var otherFile = new FileRead(GameContent.HardwareAdvertHostname, "advert/other.msg");
        var triggering = new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath);

        game.Publish(otherFile);
        Assert.Empty(game.Sent);

        game.Publish(triggering);

        var sent = Assert.Single(game.Sent);
        var command = Assert.IsType<ApplyRuleCommand>(sent.Command);
        Assert.Equal(ProgressionRules.ReadHardwareAdvertId, command.RuleId);
        Assert.Same(triggering, command.TriggeringEvent);
        Assert.Equal(Actor.System, sent.Actor);
    }

    [Fact]
    public void ProgressionRuleService_AfterDispose_StopsSubmittingCommands()
    {
        var game = new RecordingGame();
        var service = new ProgressionRuleService(game);
        service.Dispose();

        game.Publish(SuccessfulHack("n00dles"));

        Assert.Empty(game.Sent);
    }

    [Fact]
    public void ProgressionRuleService_WhenSendThrows_ContinuesHandlingLaterEvents()
    {
        var game = new RecordingGame { ThrowOnSend = true };
        using var service = new ProgressionRuleService(game);

        game.Publish(SuccessfulHack("n00dles"));
        Assert.Empty(game.Sent);

        game.ThrowOnSend = false;
        game.Publish(SuccessfulHack("n00dles"));
        Assert.Equal(2, game.Sent.Count);
        Assert.Contains(game.Sent, sent =>
            Assert.IsType<ApplyRuleCommand>(sent.Command).RuleId == ProgressionRules.FirstSuccessfulHackId);
        Assert.Contains(game.Sent, sent =>
            Assert.IsType<ApplyRuleCommand>(sent.Command).RuleId == ProgressionRules.EvaluateFactionInvitationsId);
    }

    [Fact]
    public async Task GameRuntime_FirstSuccessfulHackWithRuleService_AddsNarrativeEntryOffLoop()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = CreateNarrativeRuntime(fakeTime);
        using var rules = new ProgressionRuleService(runtime);
        var receivedEvents = new List<GameEvent>();
        var gate = new object();
        var added = new TaskCompletionSource<(NarrativeEntryAdded Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is not (HackCompleted or RuleApplied or NarrativeEntryAdded))
                return;

            lock (gate)
                receivedEvents.Add(gameEvent);
            if (gameEvent is NarrativeEntryAdded { DefinitionId: GameContent.FirstHackEntryId } entry)
                added.TrySetResult((entry, Environment.CurrentManagedThreadId));
        });

        await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        var started = await runtime.SendAsync(new HackCommand(), Actor.Terminal, TestCancellation);
        Assert.True(started.IsSuccess);

        fakeTime.Advance(started.Value!.Duration + TimeSpan.FromMilliseconds(50));
        var (entryEvent, threadId) = await added.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.NotEqual(runtime.LoopThreadId, threadId);
        Assert.Equal(GameContent.FirstHackEntryId, entryEvent.DefinitionId);
        Assert.Equal("First successful breach on n00dles. Something is listening back.", entryEvent.Text);
        Assert.Equal(ProgressionScope.Permanent, entryEvent.Scope);

        Assert.Contains(
            runtime.Current.Narrative.Entries,
            narrative => narrative.DefinitionId == GameContent.FirstScanEntryId);
        var entry = Assert.Single(
            runtime.Current.Narrative.Entries,
            narrative => narrative.DefinitionId == GameContent.FirstHackEntryId);
        Assert.Equal(entryEvent.EntryId, entry.EntryId);
        Assert.Equal(entryEvent.DefinitionId, entry.DefinitionId);
        Assert.Equal(entryEvent.Text, entry.Text);
        Assert.Equal(entryEvent.Scope, entry.Scope);
        Assert.False(entry.Seen);

        lock (gate)
        {
            var hackIndex = receivedEvents.FindIndex(gameEvent => gameEvent is HackCompleted);
            var ruleIndex = receivedEvents.FindIndex(gameEvent =>
                gameEvent is RuleApplied applied && applied.RuleId == ProgressionRules.FirstSuccessfulHackId);
            var entryIndex = receivedEvents.FindIndex(gameEvent =>
                gameEvent is NarrativeEntryAdded { DefinitionId: GameContent.FirstHackEntryId });
            Assert.True(hackIndex >= 0);
            Assert.True(ruleIndex > hackIndex);
            Assert.True(entryIndex > ruleIndex);
        }
    }

    [Fact]
    public async Task GameRuntime_FailedHackWithRuleService_AddsNoNarrativeEntry()
    {
        var fakeTime = new FakeTimeProvider();
        var setup = GameSetup.Starter with
        {
            RandomSeed = 0,
            Balance = BalanceConfig.Default with { HackingChanceMultiplier = 0 }
        };
        using var runtime = CreateNarrativeRuntime(fakeTime, setup);
        using var rules = new ProgressionRuleService(runtime);
        var completed = new TaskCompletionSource<HackCompleted>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is HackCompleted hack)
                completed.TrySetResult(hack);
        });

        await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        var started = await runtime.SendAsync(new HackCommand(), Actor.Terminal, TestCancellation);
        Assert.True(started.IsSuccess);

        fakeTime.Advance(started.Value!.Duration + TimeSpan.FromMilliseconds(50));
        var hack = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.Terminal, TestCancellation);
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.False(hack.Succeeded);
        Assert.DoesNotContain(runtime.Current.Narrative.Entries, entry => entry.DefinitionId == GameContent.FirstHackEntryId);
    }

    private static HackCompleted SuccessfulHack(string hostname) =>
        new(1, hostname, true, 10m, 3.002, 12.5);

    private static void ExecuteApplyRule(GameEngine engine, GameEvent triggeringEvent)
    {
        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstSuccessfulHackId, triggeringEvent),
            Actor.System);
        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        engine.Commit();
    }

    private static GameRuntime CreateNarrativeRuntime(FakeTimeProvider fakeTime, GameSetup? setup = null) => new(
        TestGame.WithRemoteConnect(setup ?? (GameSetup.Starter with { RandomSeed = 0 })),
        new GameLoopOptions
        {
            FixedStep = TimeSpan.FromMilliseconds(50),
            MaxStepsPerIteration = 256,
            MaxBatchSize = 32
        },
        fakeTime,
        TaskPoolScheduler.Default);

    private sealed class RecordingGame : IGame
    {
        private readonly Subject<GameEvent> eventSubject = new();

        public List<(object Command, Actor Actor)> Sent { get; } = [];

        public bool ThrowOnSend { get; set; }

        public GameView Current => throw new InvalidOperationException("Current must not be accessed.");

        public IObservable<GameView> Views => throw new InvalidOperationException("Views must not be accessed.");

        public IObservable<GameEvent> Events => eventSubject.AsObservable();

        public GameClock Clock => throw new InvalidOperationException("Clock must not be accessed.");

        public Task<CommandResult<TResult>> SendAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnSend)
                throw new InvalidOperationException("Simulated send failure.");
            Sent.Add((command, actor));
            return Task.FromResult(CommandResult<TResult>.Success(default!));
        }

        public Task<TResult> QueryAsync<TResult>(
            IQuery<TResult> query,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Queries must not be accessed.");

        public void Publish(GameEvent gameEvent) => eventSubject.OnNext(gameEvent);
    }
}
