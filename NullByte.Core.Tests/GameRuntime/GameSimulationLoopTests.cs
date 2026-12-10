using NullByte.Domain.Activities;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Simulation;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSimulationLoopTests
{
    [Fact]
    public async Task GameLoop_AdvancesSimulationOnOwnerThreadInConfiguredFixedSteps()
    {
        var simulation = new RecordingSimulation();
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromMilliseconds(50)),
            simulation, activityCatalog: ActivityCatalog.Empty);

        try
        {
            var execution = await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            await WaitForSimulationTimeAsync(game, TimeSpan.FromMilliseconds(50));

            Assert.Equal(TimeSpan.FromMilliseconds(50), execution.Duration);
            Assert.NotEqual(Environment.CurrentManagedThreadId, execution.ThreadId);
            Assert.True(game.Clock.SimulationTime >= TimeSpan.FromMilliseconds(50));
            Assert.Equal(0L, game.Clock.SimulationTime.Ticks % TimeSpan.FromMilliseconds(50).Ticks);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }


    [Fact]
    public async Task GameLoop_ProcessesCommandAndSimulationFactsBeforePublishingOrderedTickEvents()
    {
        var timeProvider = new ManualTimeProvider();
        var phases = new List<string>();
        var simulation = new FactProducingSimulation(phases);
        var processor = new RecordingFactsProcessor(phases);
        var handler = new FactProducingCommandHandler(timeProvider, phases);
        var registry = new CommandHandlerRegistry();
        registry.Register<ProduceFactCommand, int>(handler);
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            simulation,
            processor, activityCatalog: ActivityCatalog.Empty);
        var observer = new OrderedEventObserver(2);
        using var subscription = game.Events.Subscribe(observer);

        try
        {
            var result = await game.SubmitAsync(
                new ProduceFactCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            phases.Add("publish");
            var events = await observer.Received.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "command", "simulation", "consequences", "publish" }, phases);
            Assert.Equal(new[] { "command.completed", "simulation.completed" }, processor.FactIds);
            Assert.Equal(new long[] { 1, 2 }, events.Select(gameEvent => gameEvent.Sequence));
            Assert.Equal(new[] { "Command", "Consequences" }, events.Cast<TestGameEvent>().Select(gameEvent => gameEvent.Name));
            Assert.Equal(processor.ExpectedPlayerMoney, game.Current.PlayerMoney);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }



    [Fact]
    public async Task GameLoop_PausedCommandBatch_ProcessesFactsWithoutWaitingForASimulationStep()
    {
        var processor = new FactCollectionProcessor();
        var registry = new CommandHandlerRegistry();
        registry.Register<StageFactCommand, int>(new StageFactHandler());
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: new ManualTimeProvider()),
            factsProcessor: processor, activityCatalog: ActivityCatalog.Empty);
        game.Clock.Pause();

        try
        {
            var result = await game.SubmitAsync(
                new StageFactCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            var facts = await processor.ProcessedFacts.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "command.completed" }, facts.Select(fact => fact.Id));
            Assert.Equal(TimeSpan.Zero, game.Clock.SimulationTime);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private sealed record StageFactCommand : ICommand<int>;

    private sealed class StageFactHandler : ICommandHandler<StageFactCommand, int>
    {
        public CommandResult<int> Handle(
            StageFactCommand command,
            GameState state,
            CommandContext context)
        {
            context.PublishFact(new TestFact("command.completed"));
            return CommandResult<int>.Success(1);
        }
    }

    [Fact]
    public async Task GameLoop_FailedCommand_DoesNotForwardStagedFactsToConsequences()
    {
        var processor = new FactCollectionProcessor();
        var registry = new CommandHandlerRegistry();
        registry.Register<FailFactCommand, int>(new FailFactHandler());
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: new ManualTimeProvider()),
            factsProcessor: processor, activityCatalog: ActivityCatalog.Empty);

        try
        {
            var result = await game.SubmitAsync(
                new FailFactCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            Assert.Equal(CommandResultStatus.Failed, result.Status);
            var facts = await processor.ProcessedFacts.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Assert.Empty(facts);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private sealed record FailFactCommand : ICommand<int>;

    private sealed class FailFactHandler : ICommandHandler<FailFactCommand, int>
    {
        public CommandResult<int> Handle(
            FailFactCommand command,
            GameState state,
            CommandContext context)
        {
            context.PublishFact(new TestFact("command.failed"));
            return CommandResult<int>.Failed("expected-failure", "Expected failure.");
        }
    }

    private sealed class FactCollectionProcessor : IFactsProcessor
    {
        public TaskCompletionSource<IReadOnlyList<IGameFact>> ProcessedFacts { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context) =>
            ProcessedFacts.TrySetResult(facts);
    }

    private sealed record ProduceFactCommand : ICommand<int>;

    private sealed record TestFact(string Id) : IGameFact;

    private sealed record TestGameEvent(long Sequence, string Name) : GameEvent(Sequence);

    private sealed class FactProducingCommandHandler(
        ManualTimeProvider timeProvider,
        List<string> phases) : ICommandHandler<ProduceFactCommand, int>
    {
        public CommandResult<int> Handle(
            ProduceFactCommand command,
            GameState state,
            CommandContext context)
        {
            phases.Add("command");
            context.PublishFact(new TestFact("command.completed"));
            context.PublishEvent(sequence => new TestGameEvent(sequence, "Command"));
            timeProvider.Advance(TimeSpan.FromMilliseconds(50));
            return CommandResult<int>.Success(1);
        }
    }

    private sealed class FactProducingSimulation(List<string> phases) : IGameSimulation
    {
        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            phases.Add("simulation");
            return [new TestFact("simulation.completed")];
        }
    }

    private sealed class RecordingFactsProcessor(List<string> phases)
        : IFactsProcessor
    {
        public IReadOnlyList<string> FactIds { get; private set; } = [];

        public decimal ExpectedPlayerMoney { get; private set; }

        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
        {
            phases.Add("consequences");
            FactIds = facts.Select(fact => fact.Id).ToArray();
            ExpectedPlayerMoney = state.Player.Money + 10m;
            state.Player.AddMoney(10m);
            context.PublishEvent(sequence => new TestGameEvent(sequence, "Consequences"));
        }
    }

    private sealed class OrderedEventObserver(int expectedCount) : IObserver<GameEvent>
    {
        private readonly object sync = new();
        private readonly List<GameEvent> events = [];

        public TaskCompletionSource<IReadOnlyList<GameEvent>> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
            lock (sync)
            {
                events.Add(value);
                if (events.Count == expectedCount)
                    Received.TrySetResult(events.ToArray());
            }
        }

        public void OnError(Exception error) => Received.TrySetException(error);

        public void OnCompleted()
        {
            if (!Received.Task.IsCompleted)
                Received.TrySetException(new InvalidOperationException("The event stream completed before all expected events arrived."));
        }
    }

    [Fact]
    public async Task GameLoop_Pause_StopsSimulationUntilResumed()
    {
        var simulation = new RecordingSimulation();
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            simulation: simulation, activityCatalog: ActivityCatalog.Empty);

        try
        {
            await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            game.Clock.Pause();
            var stepCountAtPause = simulation.StepCount;
            await Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);

            Assert.Equal(stepCountAtPause, simulation.StepCount);

            game.Clock.Resume();
            await simulation.WaitForStepCountAsync(stepCountAtPause + 1);
            Assert.True(simulation.StepCount > stepCountAtPause);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    [Fact]
    public async Task GameLoop_PublishesCommandsWhileClockIsPaused()
    {
        var simulation = new RecordingSimulation();
        var registry = new CommandHandlerRegistry();
        registry.Register<PingCommand, int>(new PingHandler());
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            simulation: simulation, activityCatalog: ActivityCatalog.Empty);

        try
        {
            await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            game.Clock.Pause();
            var stepCountAtPause = simulation.StepCount;
            var result = await game.SubmitAsync(
                new PingCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(stepCountAtPause, simulation.StepCount);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    [Fact]
    public async Task GameLoop_WhenSimulationStepFails_DoesNotConsumeTimeOrPublishPartialState()
    {
        var initialState = GameRuntimeTestFactory.CreateState();
        var simulation = new FailingSimulation();
        var game = new Game(
            initialState,
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            simulation: simulation, activityCatalog: ActivityCatalog.Empty);
        var initialView = game.Current;

        await simulation.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await game.DisposeAsync());

        Assert.Equal(TimeSpan.Zero, game.Clock.SimulationTime);
        Assert.Same(initialView, game.Current);
    }

    [Fact]
    public async Task GameLoop_WhenSimulationStepFails_RejectsSubsequentSubmissions()
    {
        var simulation = new FailingSimulation();
        var registry = new CommandHandlerRegistry();
        registry.Register<PingCommand, int>(new PingHandler());
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            simulation: simulation, activityCatalog: ActivityCatalog.Empty);
        var observer = new CompletionObserver();
        using var subscription = game.Events.Subscribe(observer);

        try
        {
            await simulation.Started.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            // A faulted runtime ends its streams with an error, not with a normal completion.
            var streamError = await Assert.ThrowsAsync<InvalidOperationException>(
                () => observer.Completed.Task.WaitAsync(
                    TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken));
            Assert.Contains("faulted", streamError.Message);

            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await game.SubmitAsync(
                    new PingCommand(),
                    new Actor(ActorKind.Terminal, ""),
                    TestContext.Current.CancellationToken));

            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await game.DisposeAsync());
        }
        finally
        {
            try
            {
                await game.DisposeAsync();
            }
            catch (InvalidOperationException)
            {
                // The runtime failure is expected and has already been asserted.
            }
        }
    }

    [Fact]
    public async Task GameLoop_AfterLongStall_SimulatesOnlyTheAccumulatedTimeLimit()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider,
                maximumAccumulatedTime: TimeSpan.FromMilliseconds(100)), activityCatalog: ActivityCatalog.Empty);

        timeProvider.Advance(TimeSpan.FromHours(1));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Clock.SimulationTime < TimeSpan.FromMilliseconds(100))
            await Task.Delay(1, timeout.Token);

        // Give a runaway catch-up a chance to show itself before asserting.
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromMilliseconds(100), game.Clock.SimulationTime);
        Assert.True(game.Clock.DiscardedTime > TimeSpan.FromMinutes(59));
    }

    [Fact]
    public async Task GameLoop_ProcessesCommandBatchBeforeAdvancingSimulation()
    {
        var simulation = new StateRecordingSimulation();
        var registry = new CommandHandlerRegistry();
        registry.Register<SetMoneyCommand, decimal>(new SetMoneyHandler());
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromMilliseconds(500)),
            simulation, activityCatalog: ActivityCatalog.Empty);

        try
        {
            var result = await game.SubmitAsync(
                new SetMoneyCommand(42),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            var observedMoney = await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(42m, observedMoney);
            Assert.Equal(42m, game.Current.PlayerMoney);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }


    [Fact]
    public async Task GameLoop_PublishesEachCompletedSimulationStepBeforeTheNextStep()
    {
        var simulation = new SnapshotObservingSimulation();
        using var simulationReady = simulation.Ready;
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromMilliseconds(20)),
            simulation, activityCatalog: ActivityCatalog.Empty);
        simulation.GetCurrentView = () => game.Current;
        simulation.Ready.Set();

        try
        {
            var previousSnapshotMoney = await simulation.SecondStepPreviousSnapshot.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            await WaitForSimulationTimeAsync(game, TimeSpan.FromMilliseconds(40));
            await WaitForCurrentMoneyAsync(game, 2m);

            Assert.Equal(1m, previousSnapshotMoney);
            Assert.True(game.Current.PlayerMoney >= 2m);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }


    [Fact]
    public async Task GameLoop_ProcessesQueuedCommandsBeforeCatchingUpSimulationBacklog()
    {
        var simulation = new BlockingBacklogSimulation();
        using var releaseFirstStep = simulation.ReleaseFirstStep;
        var handler = new StepCountRecordingHandler(simulation);
        var registry = new CommandHandlerRegistry();
        registry.Register<ReadStepCountCommand, int>(handler);
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                maximumSimulationStepsPerIteration: 1),
            simulation, activityCatalog: ActivityCatalog.Empty);

        try
        {
            await simulation.FirstStepStarted.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            var submission = game.SubmitAsync(
                new ReadStepCountCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
            simulation.ReleaseFirstStep.Set();
            var result = await submission.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(1, handler.StepCountAtExecution);
        }
        finally
        {
            simulation.ReleaseFirstStep.Set();
            await game.DisposeAsync();
        }
    }


    [Fact]
    public async Task GameLoop_SystemCommandSubmittedDuringTick_IsProcessedInTheNextBatch()
    {
        Game? game = null;
        var simulation = new SystemCommandSimulation();
        using var simulationReady = simulation.Ready;
        var handler = new SimulationTimeRecordingHandler(() => game!.Clock.SimulationTime);
        var registry = new CommandHandlerRegistry();
        registry.Register<SystemCommand, TimeSpan>(handler);
        game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(maximumSimulationStepsPerIteration: 1),
            simulation, activityCatalog: ActivityCatalog.Empty);
        simulation.Game = game;
        simulation.Ready.Set();

        try
        {
            var result = await handler.ExecutionTime.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(TimeSpan.FromMilliseconds(50), result);

            var commandResult = await simulation.SubmittedCommand!.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Assert.True(commandResult.IsSuccess);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private sealed record SystemCommand : ICommand<TimeSpan>;

    private sealed class SimulationTimeRecordingHandler(Func<TimeSpan> getSimulationTime)
        : ICommandHandler<SystemCommand, TimeSpan>
    {
        public TaskCompletionSource<TimeSpan> ExecutionTime { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CommandResult<TimeSpan> Handle(
            SystemCommand command,
            GameState state,
            CommandContext context)
        {
            var simulationTime = getSimulationTime();
            ExecutionTime.TrySetResult(simulationTime);
            return CommandResult<TimeSpan>.Success(simulationTime);
        }
    }

    private sealed class SystemCommandSimulation : IGameSimulation
    {
        private int submitted;

        public IGame? Game { get; set; }

        public ManualResetEventSlim Ready { get; } = new();

        public Task<CommandResult<TimeSpan>>? SubmittedCommand { get; private set; }

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            if (!Ready.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The system-command test was not initialized.");

            if (Interlocked.Exchange(ref submitted, 1) != 0)
                return [];

            SubmittedCommand = Game!.SubmitAsync(
                new SystemCommand(),
                new Actor(ActorKind.System, "tick-test-system"));
            return [];
        }
    }

    private sealed record ReadStepCountCommand : ICommand<int>;

    private sealed class StepCountRecordingHandler(BlockingBacklogSimulation simulation)
        : ICommandHandler<ReadStepCountCommand, int>
    {
        public int StepCountAtExecution { get; private set; }

        public CommandResult<int> Handle(
            ReadStepCountCommand command,
            GameState state,
            CommandContext context)
        {
            StepCountAtExecution = simulation.StepCount;
            return CommandResult<int>.Success(StepCountAtExecution);
        }
    }

    private sealed class BlockingBacklogSimulation : IGameSimulation
    {
        private int stepCount;

        public TaskCompletionSource FirstStepStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ManualResetEventSlim ReleaseFirstStep { get; } = new();

        public int StepCount => Volatile.Read(ref stepCount);

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            var currentStep = Interlocked.Increment(ref stepCount);
            if (currentStep == 1)
            {
                FirstStepStarted.TrySetResult();
                if (!ReleaseFirstStep.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("The test did not release the first simulation step.");
            }

            return [];
        }
    }

    private sealed class SnapshotObservingSimulation : IGameSimulation
    {
        private int stepCount;

        public Func<GameDynamicView>? GetCurrentView { get; set; }

        public ManualResetEventSlim Ready { get; } = new();

        public TaskCompletionSource<decimal> SecondStepPreviousSnapshot { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            if (!Ready.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The snapshot observer was not initialized.");

            var currentStep = Interlocked.Increment(ref stepCount);
            if (currentStep == 2)
                SecondStepPreviousSnapshot.TrySetResult(GetCurrentView!().PlayerMoney);

            state.Player.AddMoney(1);
            return [];
        }
    }

    private static async Task WaitForSimulationTimeAsync(Game game, TimeSpan expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Clock.SimulationTime < expected)
            await Task.Delay(1, timeout.Token);
    }

    private static async Task WaitForCurrentMoneyAsync(Game game, decimal expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.PlayerMoney < expected)
            await Task.Delay(1, timeout.Token);
    }

    private sealed record SetMoneyCommand(decimal Amount) : ICommand<decimal>;

    private sealed class SetMoneyHandler : ICommandHandler<SetMoneyCommand, decimal>
    {
        public CommandResult<decimal> Handle(
            SetMoneyCommand command,
            GameState state,
            CommandContext context)
        {
            state.Player.AddMoney(command.Amount);
            return CommandResult<decimal>.Success(state.Player.Money);
        }
    }

    private sealed class StateRecordingSimulation : IGameSimulation
    {
        public TaskCompletionSource<decimal> FirstStep { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            FirstStep.TrySetResult(state.Player.Money);
            return [];
        }
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(
            PingCommand command,
            GameState state,
            CommandContext context) => CommandResult<int>.Success(1);
    }

    private sealed class CompletionObserver : IObserver<GameEvent>
    {
        public TaskCompletionSource Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
        }

        public void OnError(Exception error) => Completed.TrySetException(error);

        public void OnCompleted() => Completed.TrySetResult();
    }

    private sealed class FailingSimulation : IGameSimulation
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            state.Player.AddMoney(100);
            Started.TrySetResult();
            throw new InvalidOperationException("Simulated step failure.");
        }
    }

    private sealed class RecordingSimulation : IGameSimulation
    {
        private readonly object sync = new();
        private readonly List<TimeSpan> durations = [];

        public TaskCompletionSource<(TimeSpan Duration, int ThreadId)> FirstStep { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int StepCount
        {
            get
            {
                lock (sync)
                    return durations.Count;
            }
        }

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            lock (sync)
                durations.Add(elapsedTime);

            FirstStep.TrySetResult((elapsedTime, Environment.CurrentManagedThreadId));
            return [];
        }

        public async Task WaitForStepCountAsync(int expectedCount)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (StepCount < expectedCount)
                await Task.Delay(10, timeout.Token);
        }
    }
}
