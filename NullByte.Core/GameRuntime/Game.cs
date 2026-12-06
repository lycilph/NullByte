using System.Collections.Immutable;
using System.Threading.Channels;
using NullByte.Domain;
using NullByte.Domain.Simulation;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Runs commands against one authoritative GameState on a dedicated owner thread.
/// The caller transfers ownership of the initial state to this instance and must not
/// access or mutate it after construction.
/// </summary>
public sealed class Game : IGame
{
    private readonly GameState state;
    private readonly CommandHandlerRegistry handlers;
    private readonly IActorPolicy actorPolicy;
    private readonly GameRuntimeOptions options;
    private readonly IGameSimulation simulation;
    private readonly GameClock clock;
    private readonly Channel<QueuedCommand> mailbox;
    private readonly GameEventStream eventStream = new();
    private readonly Task eventDeliveryTask;
    private readonly TaskCompletionSource executionCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private GameView current;
    private long nextEventSequence;
    private int disposeStarted;

    public Game(
        GameState initialState,
        CommandHandlerRegistry handlers,
        IActorPolicy actorPolicy,
        GameRuntimeOptions? options = null,
        IGameSimulation? simulation = null)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(actorPolicy);

        this.state = initialState;
        this.handlers = handlers;
        this.actorPolicy = actorPolicy;
        this.options = options ?? new GameRuntimeOptions();
        this.simulation = simulation ?? new GameSimulation();
        clock = new GameClock(this.options.TimeProvider);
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
        var executionThread = new Thread(Run)
        {
            IsBackground = true,
            Name = "NullByte Game"
        };
        executionThread.Start();
    }

    public GameView Current => Volatile.Read(ref current);

    public IObservable<GameEvent> Events => eventStream;

    public GameClock Clock => clock;

    public async Task<CommandResult<TResult>> SubmitAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        cancellationToken.ThrowIfCancellationRequested();

        if (Volatile.Read(ref disposeStarted) != 0)
            throw new ObjectDisposedException(nameof(Game));

        var queuedCommand = new QueuedCommand<TResult>(command, actor);

        try
        {
            await mailbox.Writer.WriteAsync(queuedCommand, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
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
            await eventDeliveryTask.ConfigureAwait(false);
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

                foreach (var queuedCommand in batch)
                {
                    try
                    {
                        var context = new CommandContext(queuedCommand.Actor, CreateEvent);
                        publishedEvents.AddRange(queuedCommand.Execute(handlers, actorPolicy, state, context));
                    }
                    catch (Exception)
                    {
                        queuedCommand.SetUnexpectedFailure();
                    }
                }

                clock.AccumulateElapsedTime();
                var completedSteps = 0;
                var commandsPublished = false;

                while (completedSteps < options.MaximumSimulationStepsPerIteration &&
                       clock.HasAvailableStep(options.FixedStepDuration))
                {
                    // The clock consumes this duration only after the domain step succeeds.
                    simulation.Advance(state, options.FixedStepDuration);
                    EvaluateConsequences();
                    clock.CompleteStep(options.FixedStepDuration);
                    completedSteps++;

                    PublishSnapshotAndEvents(publishedEvents);
                    publishedEvents.Clear();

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
                if (batch.Count > 0 && !commandsPublished)
                {
                    PublishSnapshotAndEvents(publishedEvents);

                    foreach (var queuedCommand in batch)
                        queuedCommand.CompleteAfterPublication();
                }

                if (batch.Count > 0 || completedSteps > 0)
                    Thread.Yield();

                if (mailbox.Reader.Completion.IsCompleted)
                {
                    while (mailbox.Reader.TryRead(out var remainingCommand))
                        remainingCommand.SetException(new ObjectDisposedException(nameof(Game)));

                    executionCompletion.TrySetResult();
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
                        executionCompletion.TrySetResult();
                        break;
                    }

                    waitToRead = null;
                }
            }
        }
        catch (Exception exception)
        {
            while (mailbox.Reader.TryRead(out var queuedCommand))
                queuedCommand.SetException(exception);

            foreach (var queuedCommand in batch)
                queuedCommand.SetException(exception);

            executionCompletion.TrySetException(exception);
        }
        finally
        {
            eventStream.Complete();
        }
    }

    private static void EvaluateConsequences()
    {
        // M2 establishes the tick phase; gameplay facts, progression and narrative
        // consequence processors are introduced in later milestones.
    }

    private void PublishSnapshotAndEvents(IReadOnlyList<GameEvent> publishedEvents)
    {
        Volatile.Write(ref current, CreateView(state));

        foreach (var gameEvent in publishedEvents)
        {
            if (!eventStream.Publish(gameEvent))
                throw new InvalidOperationException("The game event stream is no longer accepting events.");
        }
    }

    private GameEvent CreateEvent(Func<long, GameEvent> create)
    {
        ArgumentNullException.ThrowIfNull(create);

        var sequence = checked(++nextEventSequence);
        var gameEvent = create(sequence);

        if (gameEvent is null || gameEvent.Sequence != sequence)
            throw new InvalidOperationException("The event factory must create an event with the supplied sequence.");

        return gameEvent;
    }

    private static GameView CreateView(GameState gameState)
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

        return new GameView(gameState.Player.Money, servers);
    }

    private abstract class QueuedCommand(Actor actor)
    {
        public Actor Actor { get; } = actor;

        public abstract IReadOnlyList<GameEvent> Execute(
            CommandHandlerRegistry handlers,
            IActorPolicy actorPolicy,
            GameState state,
            CommandContext context);

        public abstract void CompleteAfterPublication();

        public abstract void SetUnexpectedFailure();

        public abstract void SetException(Exception exception);
    }

    private sealed class QueuedCommand<TResult>(
        ICommand<TResult> command,
        Actor actor) : QueuedCommand(actor)
    {
        private CommandResult<TResult>? result;

        public TaskCompletionSource<CommandResult<TResult>> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override IReadOnlyList<GameEvent> Execute(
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
                    return [];
                }

                var commandResult = handlers.Handle(command, state, context);
                result = commandResult;
                return commandResult.IsSuccess ? context.PendingEvents : [];
            }
            finally
            {
                context.Complete();
            }
        }

        public override void CompleteAfterPublication()
        {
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
