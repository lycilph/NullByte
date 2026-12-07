using System.Collections.Immutable;
using System.Threading.Channels;
using NullByte.Domain;
using NullByte.Core.Persistence;
using NullByte.Domain.Facts;
using NullByte.Domain.Simulation;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Runs commands against one authoritative GameState on a dedicated owner thread.
/// The caller transfers ownership of the initial state to this instance and must not
/// access or mutate it after construction.
/// </summary>
public sealed class Game : IGame, IGameSaveSnapshotSource
{
    private const long provisionalSequence = 0;

    private readonly GameState state;
    private readonly CommandHandlerRegistry handlers;
    private readonly IActorPolicy actorPolicy;
    private readonly GameRuntimeOptions options;
    private readonly IGameSimulation simulation;
    private readonly IGameConsequenceProcessor? consequenceProcessor;
    private readonly GameClock clock;
    private readonly object snapshotSync = new();
    private readonly Channel<QueuedCommand> mailbox;
    private readonly List<ITimedOperation> activeOperations = [];
    private readonly List<QueuedCommand> pendingCommands = [];
    private readonly List<QueuedCommand> readyCommands = [];
    private readonly GameEventStream eventStream = new();
    private readonly GameViewStream viewStream = new();
    private readonly Task eventDeliveryTask;
    private readonly Task viewDeliveryTask;
    private readonly TaskCompletionSource executionCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private GameView current;
    private Exception? executionFailure;
    private long nextEventSequence;
    private int disposeStarted;

    public Game(
        GameState initialState,
        CommandHandlerRegistry handlers,
        IActorPolicy actorPolicy,
        GameRuntimeOptions? options = null,
        IGameSimulation? simulation = null,
        IGameConsequenceProcessor? consequenceProcessor = null,
        GameClockRestoreState? clockRestoreState = null)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(actorPolicy);

        this.state = initialState;
        this.handlers = handlers;
        this.actorPolicy = actorPolicy;
        this.options = options ?? new GameRuntimeOptions();
        this.simulation = simulation ?? new GameSimulation();
        this.consequenceProcessor = consequenceProcessor;
        clock = new GameClock(this.options.TimeProvider, clockRestoreState);
        this.handlers.Seal();

        current = CreateView(initialState);
        mailbox = Channel.CreateBounded<QueuedCommand>(
            new BoundedChannelOptions(this.options.MailboxCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

        eventDeliveryTask = Task.Run(eventStream.RunAsync);
        viewDeliveryTask = Task.Run(viewStream.RunAsync);
        var executionThread = new Thread(Run)
        {
            IsBackground = true,
            Name = "NullByte Game"
        };
        executionThread.Start();
    }

    public GameView Current => Volatile.Read(ref current);

    public IObservable<GameView> Views => viewStream;

    public IObservable<GameEvent> Events => eventStream;

    public GameClock Clock => clock;

    /// <summary>
    /// Captures the latest immutable published state together with the clock progress.
    /// Pending timed operations are intentionally excluded from persistence.
    /// </summary>
    public GameSaveSnapshot CaptureSaveSnapshot(string contentId, string contentVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentVersion);

        lock (snapshotSync)
        {
            var view = Current;
            var servers = view.Servers
                .Select(server => new GameSaveServerSnapshot(
                    Guid.Parse(server.Id),
                    server.Hostname,
                    server.Money,
                    server.MaximumMoney,
                    server.MinimumSecurity,
                    server.Security,
                    server.RamGb,
                    server.HasRootAccess))
                .ToImmutableArray();

            var connections = view.Servers
                .SelectMany(server => server.ConnectedServerIds
                    .Where(connectedId => StringComparer.Ordinal.Compare(server.Id, connectedId) < 0)
                    .Select(connectedId => new GameSaveConnectionSnapshot(
                        Guid.Parse(server.Id),
                        Guid.Parse(connectedId))))
                .ToImmutableArray();

            var clockState = clock.CaptureRestoreState();

            return new GameSaveSnapshot(
                state.CreatedAt,
                view.PlayerMoney,
                clockState.SimulationTime,
                clockState.AccumulatedTime,
                clockState.SimulationTick,
                clockState.SpeedMultiplier,
                servers,
                connections,
                contentId,
                contentVersion);
        }
    }

    public async Task<CommandResult<TResult>> SubmitAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        cancellationToken.ThrowIfCancellationRequested();

        var failure = Volatile.Read(ref executionFailure);
        if (failure is not null)
            throw CreateRuntimeFailureException(failure);

        if (Volatile.Read(ref disposeStarted) != 0)
            throw new ObjectDisposedException(nameof(Game));

        var queuedCommand = new QueuedCommand<TResult>(command, actor);

        try
        {
            await mailbox.Writer.WriteAsync(queuedCommand, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            failure = Volatile.Read(ref executionFailure);
            if (failure is not null)
                throw CreateRuntimeFailureException(failure);

            throw new ObjectDisposedException(nameof(Game));
        }

        // Cancellation after mailbox acceptance does not abandon an accepted state transition.
        return await queuedCommand.Completion.Task.ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposeStarted, 1) == 0)
            mailbox.Writer.TryComplete();

        try
        {
            await executionCompletion.Task.ConfigureAwait(false);
        }
        finally
        {
            await Task.WhenAll(eventDeliveryTask, viewDeliveryTask).ConfigureAwait(false);
        }
    }

    private void Run()
    {
        var batch = new List<QueuedCommand>(options.MaximumCommandsPerBatch);
        Task<bool>? waitToRead = null;

        try
        {
            while (true)
            {
                batch.Clear();
                while (batch.Count < options.MaximumCommandsPerBatch &&
                       mailbox.Reader.TryRead(out var queuedCommand))
                {
                    batch.Add(queuedCommand);
                }

                var publishedEvents = new List<GameEvent>();
                var pendingFacts = new List<IGameFact>();

                Monitor.Enter(snapshotSync);
                try
                {
                    foreach (var queuedCommand in batch)
                    {
                        try
                        {
                            var context = new CommandContext(queuedCommand.Actor, StageEvent, CancelOperation, CancelOwnedOperations);
                            var execution = queuedCommand.Execute(handlers, actorPolicy, state, context);
                            publishedEvents.AddRange(execution.Events);
                            pendingFacts.AddRange(execution.Facts);
                            activeOperations.AddRange(execution.Operations);
                            if (queuedCommand.IsPending)
                                pendingCommands.Add(queuedCommand);
                        }
                        catch (Exception exception)
                        {
                            ReportCommandException(exception);
                            queuedCommand.SetUnexpectedFailure();
                        }
                    }
    
                    CollectResolvedCommands();
    
                    clock.AccumulateElapsedTime();
                    var completedSteps = 0;
                    var commandsPublished = false;
    
                    while (completedSteps < options.MaximumSimulationStepsPerIteration &&
                           clock.HasAvailableStep(options.FixedStepDuration))
                    {
                        // The clock consumes this duration only after the domain step succeeds.
                        var simulationFacts = simulation.Advance(state, options.FixedStepDuration);
                        ArgumentNullException.ThrowIfNull(simulationFacts);
    
                        var operationFacts = new List<IGameFact>();
                        var operationEvents = new List<GameEvent>();
                        AdvanceOperations(
                            options.FixedStepDuration,
                            operationFacts.Add,
                            eventFactory => operationEvents.Add(StageEvent(eventFactory)));
                        CollectResolvedCommands();
    
                        var tickFacts = new List<IGameFact>(pendingFacts);
                        foreach (var fact in operationFacts)
                        {
                            ValidateFact(fact);
                            tickFacts.Add(fact);
                        }
    
                        foreach (var fact in simulationFacts)
                        {
                            ValidateFact(fact);
                            tickFacts.Add(fact);
                        }
    
                        var tickEvents = new List<GameEvent>(publishedEvents);
                        tickEvents.AddRange(operationEvents);
                        ProcessConsequences(tickFacts, tickEvents);
    
                        // Build the immutable view before consuming time so projection failures
                        // cannot advance the clock without publishing a corresponding snapshot.
                        var snapshot = CreateView(state);
                        clock.CompleteStep(options.FixedStepDuration);
                        PublishSnapshotAndEvents(snapshot, tickEvents);
                        completedSteps++;
                        foreach (var readyCommand in readyCommands)
                            readyCommand.CompleteAfterPublication();
                        readyCommands.Clear();
                        publishedEvents.Clear();
                        pendingFacts.Clear();
    
                        if (!commandsPublished)
                        {
                            foreach (var queuedCommand in batch)
                                queuedCommand.CompleteAfterPublication();
    
                            commandsPublished = true;
                        }
                    }
    
                    // Commands remain responsive while the clock is paused or has only
                    // a fractional step accumulated. Their own state transition is still
                    // published as a complete command-processing boundary.
                    if ((batch.Count > 0 || readyCommands.Count > 0) && !commandsPublished)
                    {
                        ProcessConsequences(pendingFacts, publishedEvents);
                        var snapshot = CreateView(state);
                        PublishSnapshotAndEvents(snapshot, publishedEvents);
    
                        foreach (var queuedCommand in batch)
                            queuedCommand.CompleteAfterPublication();
                        foreach (var readyCommand in readyCommands)
                            readyCommand.CompleteAfterPublication();
                        readyCommands.Clear();
                    }
    
                }
                finally
                {
                    Monitor.Exit(snapshotSync);
                }

                if (batch.Count > 0 || completedSteps > 0)
                    Thread.Yield();

                if (mailbox.Reader.Completion.IsCompleted)
                {
                    CompleteShutdown();
                    break;
                }

                waitToRead ??= mailbox.Reader.WaitToReadAsync().AsTask();
                var waitDuration = clock.GetWaitDuration(options.FixedStepDuration);
                // Polling while paused keeps clock controls responsive without coupling
                // the Domain clock to threading primitives.
                if (waitDuration == Timeout.InfiniteTimeSpan || waitDuration > TimeSpan.FromMilliseconds(50))
                    waitDuration = TimeSpan.FromMilliseconds(50);

                using var delayCancellation = new CancellationTokenSource();
                var delay = Task.Delay(waitDuration, options.TimeProvider, delayCancellation.Token);
                Task.WhenAny(waitToRead, delay).GetAwaiter().GetResult();
                delayCancellation.Cancel();

                if (waitToRead.IsCompleted)
                {
                    if (!waitToRead.GetAwaiter().GetResult())
                    {
                        CompleteShutdown();
                        break;
                    }

                    waitToRead = null;
                }
            }
        }
        catch (Exception exception)
        {
            // Make the failure visible before closing the writer so concurrent submissions
            // cannot be accepted after the owner thread has stopped.
            Volatile.Write(ref executionFailure, exception);
            mailbox.Writer.TryComplete(exception);

            FailOutstandingCommands(exception, batch);

            executionCompletion.TrySetException(exception);
        }
        finally
        {
            eventStream.Complete();
            viewStream.Complete();
        }
    }

    private void CompleteShutdown()
    {
        FailOutstandingCommands(new ObjectDisposedException(nameof(Game)), []);
        executionCompletion.TrySetResult();
    }

    /// <summary>
    /// Completes every command that has not produced a result yet: queued, in the current batch,
    /// resolved but not yet published, or still waiting for an operation.
    /// </summary>
    private void FailOutstandingCommands(Exception exception, IReadOnlyList<QueuedCommand> currentBatch)
    {
        while (mailbox.Reader.TryRead(out var queuedCommand))
            queuedCommand.SetException(exception);

        foreach (var queuedCommand in currentBatch)
            queuedCommand.SetException(exception);
        foreach (var readyCommand in readyCommands)
            readyCommand.SetException(exception);
        foreach (var pendingCommand in pendingCommands)
            pendingCommand.SetException(exception);

        readyCommands.Clear();
        pendingCommands.Clear();
        activeOperations.Clear();
    }

    private void CollectResolvedCommands() =>
        pendingCommands.RemoveAll(command =>
        {
            if (!command.ResolvePending())
                return false;

            readyCommands.Add(command);
            return true;
        });

    private void ReportCommandException(Exception exception)
    {
        try
        {
            options.CommandExceptionObserver?.Invoke(exception);
        }
        catch
        {
            // A diagnostics callback must never fault the game-state owner thread.
        }
    }

    private static InvalidOperationException CreateRuntimeFailureException(Exception failure) =>
        new("The game runtime has faulted and can no longer accept commands.", failure);

    private bool CancelOperation(string operationId, Actor actor)
    {
        var operation = activeOperations.FirstOrDefault(candidate => candidate.Id == operationId);
        if (operation is null || operation.Owner != actor || !operation.Cancel())
            return false;

        activeOperations.Remove(operation);
        return true;
    }

    private int CancelOwnedOperations(Actor actor)
    {
        var ownedOperations = activeOperations
            .Where(operation => operation.Owner == actor)
            .ToArray();

        var canceledCount = 0;
        foreach (var operation in ownedOperations)
        {
            if (!operation.Cancel())
                continue;

            activeOperations.Remove(operation);
            canceledCount++;
        }

        return canceledCount;
    }

    private void AdvanceOperations(
        TimeSpan elapsedTime,
        Action<IGameFact> publishFact,
        Action<Func<long, GameEvent>> publishEvent)
    {
        for (var index = activeOperations.Count - 1; index >= 0; index--)
        {
            if (activeOperations[index].Advance(state, elapsedTime, publishFact, publishEvent))
                activeOperations.RemoveAt(index);
        }
    }

    private void ProcessConsequences(
        IReadOnlyList<IGameFact> facts,
        List<GameEvent> publishedEvents)
    {
        if (consequenceProcessor is null)
            return;

        var context = new GameTickContext(StageEvent);
        try
        {
            consequenceProcessor.Process(state, facts.ToImmutableArray(), context);
            publishedEvents.AddRange(context.PendingEvents);
        }
        finally
        {
            context.Complete();
        }
    }

    private static void ValidateFact(IGameFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);

        if (string.IsNullOrWhiteSpace(fact.Id))
            throw new InvalidOperationException("A simulation fact must have a stable identifier.");
    }

    private void PublishSnapshotAndEvents(GameView snapshot, IReadOnlyList<GameEvent> publishedEvents)
    {
        Volatile.Write(ref current, snapshot);
        if (!viewStream.Publish(snapshot))
            throw new InvalidOperationException("The game snapshot stream is no longer accepting snapshots.");

        foreach (var stagedEvent in publishedEvents)
        {
            // Sequence numbers are assigned here, in publication order, so events discarded
            // with a rejected, failed or pending command never leave gaps.
            var gameEvent = stagedEvent with { Sequence = checked(++nextEventSequence) };
            if (!eventStream.Publish(gameEvent))
                throw new InvalidOperationException("The game event stream is no longer accepting events.");
        }
    }

    /// <summary>
    /// Creates an event with a provisional sequence. The real sequence number is assigned
    /// when the event is published.
    /// </summary>
    private static GameEvent StageEvent(Func<long, GameEvent> create)
    {
        ArgumentNullException.ThrowIfNull(create);

        var gameEvent = create(provisionalSequence);

        if (gameEvent is null || gameEvent.Sequence != provisionalSequence)
            throw new InvalidOperationException("The event factory must create an event with the supplied sequence.");

        return gameEvent;
    }

    private GameView CreateView(GameState gameState)
    {
        var servers = gameState.Network.Servers
            .OrderBy(server => server.Id.ToString(), StringComparer.Ordinal)
            .Select(server => new GameServerView(
                server.Id.ToString(),
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.Security,
                server.MinimumSecurity,
                server.RamGb,
                server.HasRootAccess,
                gameState.Network.GetConnectedServers(server.Id)
                    .OrderBy(connected => connected.Id.ToString(), StringComparer.Ordinal)
                    .Select(connected => connected.Id.ToString())
                    .ToImmutableArray()))
            .ToImmutableArray();

        var operations = activeOperations
            .Select(operation => new GameOperationView(
                operation.Id, operation.Type, operation.Target, operation.Owner, operation.Elapsed, operation.Duration))
            .OrderBy(operation => operation.Id, StringComparer.Ordinal)
            .ToImmutableArray();

        return new GameView(gameState.Player.Money, servers, operations);
    }

    private abstract class QueuedCommand(Actor actor)
    {
        public Actor Actor { get; } = actor;

        public abstract CommandExecution Execute(
            CommandHandlerRegistry handlers,
            IActorPolicy actorPolicy,
            GameState state,
            CommandContext context);

        public abstract bool IsPending { get; }

        public abstract bool ResolvePending();

        public abstract void CompleteAfterPublication();

        public abstract void SetUnexpectedFailure();

        public abstract void SetException(Exception exception);
    }

    private sealed record CommandExecution(
        IReadOnlyList<GameEvent> Events,
        IReadOnlyList<IGameFact> Facts,
        IReadOnlyList<ITimedOperation> Operations)
    {
        public static CommandExecution Empty { get; } = new([], [], []);
    }

    private sealed class QueuedCommand<TResult>(
        ICommand<TResult> command,
        Actor actor) : QueuedCommand(actor)
    {
        private CommandResult<TResult>? result;

        public TaskCompletionSource<CommandResult<TResult>> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override CommandExecution Execute(
            CommandHandlerRegistry handlers,
            IActorPolicy actorPolicy,
            GameState state,
            CommandContext context)
        {
            try
            {
                var policyDecision = actorPolicy.Evaluate(Actor, command, state);
                if (!policyDecision.IsAllowed)
                {
                    result = CommandResult<TResult>.Rejected(
                        policyDecision.Code!,
                        policyDecision.Message!);
                    return CommandExecution.Empty;
                }

                var commandResult = handlers.Handle(command, state, context);
                result = commandResult;
                return commandResult.IsSuccess
                    ? new CommandExecution(context.PendingEvents, context.PendingFacts, context.PendingOperations)
                    : commandResult.IsPending
                        ? new CommandExecution([], [], context.PendingOperations)
                        : CommandExecution.Empty;
            }
            finally
            {
                context.Complete();
            }
        }

        public override bool IsPending => result?.PendingTask is { IsCompleted: false };

        public override bool ResolvePending()
        {
            if (result?.PendingTask is not { IsCompleted: true } pendingTask)
                return false;

            try
            {
                result = CommandResult<TResult>.Success(pendingTask.GetAwaiter().GetResult());
            }
            catch (OperationCanceledException)
            {
                result = CommandResult<TResult>.Rejected("operation-canceled", "The operation was canceled.");
            }
            catch
            {
                result = CommandResult<TResult>.Failed("operation-failed", "The operation could not be completed.");
            }

            return true;
        }

        public override void CompleteAfterPublication()
        {
            if (result?.PendingTask is { IsCompleted: false })
                return;

            if (result?.IsPending == true)
                ResolvePending();

            if (result is not null)
                Completion.TrySetResult(result);
            else
                SetUnexpectedFailure();
        }

        public override void SetUnexpectedFailure() =>
            result = CommandResult<TResult>.Failed(
                "command-execution-failed",
                "The command could not be completed.");

        public override void SetException(Exception exception) =>
            Completion.TrySetException(exception);
    }
}
