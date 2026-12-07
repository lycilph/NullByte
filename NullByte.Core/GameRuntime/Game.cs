using System.Collections.Immutable;
using System.Threading.Channels;
using NullByte.Core.Persistence;
using NullByte.Domain;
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

    // Polling while paused keeps clock controls responsive without coupling
    // the Domain clock to threading primitives.
    private static readonly TimeSpan maximumIdleWait = TimeSpan.FromMilliseconds(50);

    private readonly GameState state;
    private readonly CommandHandlerRegistry handlers;
    private readonly IActorPolicy actorPolicy;
    private readonly GameRuntimeOptions options;
    private readonly IGameSimulation simulation;
    private readonly IGameConsequenceProcessor? consequenceProcessor;
    private readonly GameClock clock;
    private readonly Channel<QueuedCommand> mailbox;
    private readonly OperationRegistry operations = new();
    private readonly List<QueuedCommand> pendingCommands = [];
    private readonly List<QueuedCommand> readyCommands = [];
    private readonly GameEventStream eventStream = new();
    private readonly GameViewStream viewStream = new();
    private readonly Task eventDeliveryTask;
    private readonly Task viewDeliveryTask;
    private readonly TaskCompletionSource executionCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private GameView current;
    private GameSaveSnapshot publishedSaveSnapshot;
    private Exception? executionFailure;
    private Task<bool>? waitToRead;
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

        current = GameViewFactory.Create(initialState, operations.Active);
        publishedSaveSnapshot = CreateSaveSnapshot(current);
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
    /// Returns the latest published durable state. Timed operations are deliberately excluded.
    /// Clock progress is refreshed only when its processed simulation boundary still matches the
    /// published game state; a step in progress is therefore saved as pending accumulated time.
    /// </summary>
    public GameSaveSnapshot CaptureSaveSnapshot(string contentId, string contentVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentVersion);

        var snapshot = Volatile.Read(ref publishedSaveSnapshot);
        var clockState = clock.CaptureRestoreState();

        if (clockState.SimulationTime == snapshot.SimulationTime &&
            clockState.SimulationTick == snapshot.SimulationTick)
        {
            snapshot = snapshot with
            {
                AccumulatedTime = clockState.AccumulatedTime,
                SpeedMultiplier = clockState.SpeedMultiplier
            };
        }

        return snapshot with
        {
            ContentId = contentId,
            ContentVersion = contentVersion
        };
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
        ThrowIfNotAccepting();

        var queuedCommand = new QueuedCommand<TResult>(command, actor);

        try
        {
            await mailbox.Writer.WriteAsync(queuedCommand, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            ThrowIfNotAccepting();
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

    private void ThrowIfNotAccepting()
    {
        var failure = Volatile.Read(ref executionFailure);
        if (failure is not null)
            throw CreateRuntimeFailureException(failure);

        if (Volatile.Read(ref disposeStarted) != 0)
            throw new ObjectDisposedException(nameof(Game));
    }

    // ---- Owner thread ------------------------------------------------------------------

    private void Run()
    {
        var batch = new List<QueuedCommand>(options.MaximumCommandsPerBatch);

        try
        {
            do
            {
                DrainMailbox(batch);
                var commandOutput = ExecuteCommands(batch);
                CollectResolvedCommands();

                var completedSteps = RunSimulationSteps(batch, commandOutput);

                // Commands remain responsive while the clock is paused or has only
                // a fractional step accumulated. Their own state transition is still
                // published as a complete command-processing boundary.
                if (completedSteps == 0 && (batch.Count > 0 || readyCommands.Count > 0))
                    PublishTick(commandOutput, batch, consumesStep: false);
            }
            while (WaitForWork());

            CompleteShutdown();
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

    private void DrainMailbox(List<QueuedCommand> batch)
    {
        batch.Clear();
        while (batch.Count < options.MaximumCommandsPerBatch &&
               mailbox.Reader.TryRead(out var queuedCommand))
        {
            batch.Add(queuedCommand);
        }
    }

    /// <summary>
    /// Runs the batch in FIFO order and returns the events and facts of the commands that succeeded.
    /// </summary>
    private TickBuffer ExecuteCommands(IReadOnlyList<QueuedCommand> batch)
    {
        var output = new TickBuffer();

        foreach (var queuedCommand in batch)
        {
            try
            {
                var context = new CommandContext(queuedCommand.Actor, StageEvent, operations);
                var outcome = queuedCommand.Execute(handlers, actorPolicy, state, context);

                if (outcome == CommandOutcome.Succeeded)
                {
                    output.Events.AddRange(context.PendingEvents);
                    foreach (var fact in context.PendingFacts)
                        output.AddFact(fact);
                }

                if (outcome != CommandOutcome.Discarded)
                    operations.AddRange(context.PendingOperations);

                if (queuedCommand.IsPending)
                    pendingCommands.Add(queuedCommand);
            }
            catch (Exception exception)
            {
                ReportCommandException(exception);
                queuedCommand.SetUnexpectedFailure();
            }
        }

        return output;
    }

    /// <summary>
    /// Runs as many fixed steps as the clock allows. The commands of this iteration and their
    /// output are published with the first step; later steps start from an empty buffer.
    /// </summary>
    private int RunSimulationSteps(IReadOnlyList<QueuedCommand> batch, TickBuffer commandOutput)
    {
        var stepDuration = options.FixedStepDuration;
        clock.AccumulateElapsedTime();

        var tick = commandOutput;
        var commandsToComplete = batch;
        var completedSteps = 0;

        while (completedSteps < options.MaximumSimulationStepsPerIteration &&
               clock.HasAvailableStep(stepDuration))
        {
            AdvanceSimulation(tick, stepDuration);
            PublishTick(tick, commandsToComplete, consumesStep: true);

            completedSteps++;
            tick = new TickBuffer();
            commandsToComplete = [];
        }

        return completedSteps;
    }

    private void AdvanceSimulation(TickBuffer tick, TimeSpan stepDuration)
    {
        // The clock consumes this duration only after the domain step succeeds.
        var simulationFacts = simulation.Advance(state, stepDuration);
        ArgumentNullException.ThrowIfNull(simulationFacts);

        var operationContext = new OperationContext(StageEvent);
        try
        {
            operations.Advance(state, stepDuration, operationContext);
        }
        finally
        {
            operationContext.Complete();
        }

        CollectResolvedCommands();

        // Facts are validated here, outside the operation callbacks, so an invalid fact
        // faults the runtime instead of failing only the command that owns the operation.
        tick.Events.AddRange(operationContext.PendingEvents);
        foreach (var fact in operationContext.PendingFacts)
            tick.AddFact(fact);
        foreach (var fact in simulationFacts)
            tick.AddFact(fact);
    }

    /// <summary>
    /// Processes the tick's consequences, publishes the resulting snapshot and events, and only
    /// then completes the callers whose commands are covered by this publication.
    /// </summary>
    private void PublishTick(TickBuffer tick, IReadOnlyList<QueuedCommand> commandsToComplete, bool consumesStep)
    {
        ProcessConsequences(tick);

        // Build the immutable view before consuming time so projection failures
        // cannot advance the clock without publishing a corresponding snapshot.
        var snapshot = GameViewFactory.Create(state, operations.Active);
        if (consumesStep)
            clock.CompleteStep(options.FixedStepDuration);

        Volatile.Write(ref publishedSaveSnapshot, CreateSaveSnapshot(snapshot));
        PublishSnapshotAndEvents(snapshot, tick.Events);

        foreach (var queuedCommand in commandsToComplete)
            queuedCommand.CompleteAfterPublication();
        foreach (var readyCommand in readyCommands)
            readyCommand.CompleteAfterPublication();
        readyCommands.Clear();
    }

    /// <summary>
    /// Blocks until a command arrives or the next step is due. Returns false once the mailbox is closed.
    /// </summary>
    private bool WaitForWork()
    {
        if (mailbox.Reader.Completion.IsCompleted)
            return false;

        waitToRead ??= mailbox.Reader.WaitToReadAsync().AsTask();
        var waitDuration = clock.GetWaitDuration(options.FixedStepDuration);
        if (waitDuration == Timeout.InfiniteTimeSpan || waitDuration > maximumIdleWait)
            waitDuration = maximumIdleWait;

        using var delayCancellation = new CancellationTokenSource();
        var delay = Task.Delay(waitDuration, options.TimeProvider, delayCancellation.Token);
        Task.WhenAny(waitToRead, delay).GetAwaiter().GetResult();
        delayCancellation.Cancel();

        if (!waitToRead.IsCompleted)
            return true;

        if (!waitToRead.GetAwaiter().GetResult())
            return false;

        waitToRead = null;
        return true;
    }

    private void CollectResolvedCommands() =>
        pendingCommands.RemoveAll(command =>
        {
            if (!command.ResolvePending())
                return false;

            readyCommands.Add(command);
            return true;
        });

    private void ProcessConsequences(TickBuffer tick)
    {
        if (consequenceProcessor is null)
            return;

        var context = new GameTickContext(StageEvent);
        try
        {
            consequenceProcessor.Process(state, tick.Facts.ToImmutableArray(), context);
            tick.Events.AddRange(context.PendingEvents);
        }
        finally
        {
            context.Complete();
        }
    }

    private GameSaveSnapshot CreateSaveSnapshot(GameView view)
    {
        var clockState = clock.CaptureRestoreState();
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

        return new GameSaveSnapshot(
            state.CreatedAt,
            view.PlayerMoney,
            clockState.SimulationTime,
            clockState.AccumulatedTime,
            clockState.SimulationTick,
            clockState.SpeedMultiplier,
            servers,
            connections,
            string.Empty,
            string.Empty);
    }

    private void PublishSnapshotAndEvents(GameView snapshot, IReadOnlyList<GameEvent> stagedEvents)
    {
        Volatile.Write(ref current, snapshot);
        if (!viewStream.Publish(snapshot))
            throw new InvalidOperationException("The game snapshot stream is no longer accepting snapshots.");

        foreach (var stagedEvent in stagedEvents)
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

    // ---- Shutdown and failure ----------------------------------------------------------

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
        operations.Clear();
    }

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
}
