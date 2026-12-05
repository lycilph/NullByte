using System.Collections.Immutable;
using System.Threading.Channels;
using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Runs commands against one authoritative GameState on a single asynchronous owner loop.
/// </summary>
public sealed class Game : IGame
{
    private readonly GameState state;
    private readonly CommandHandlerRegistry handlers;
    private readonly GameRuntimeOptions options;
    private readonly Channel<QueuedCommand> mailbox;
    private readonly GameEventStream eventStream = new();
    private readonly Task eventDeliveryTask;
    private readonly Task executionTask;
    private GameView current;
    private long nextEventSequence;
    private int disposeStarted;

    public Game(
        GameState initialState,
        CommandHandlerRegistry handlers,
        GameRuntimeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(handlers);

        this.state = initialState;
        this.handlers = handlers;
        this.options = options ?? new GameRuntimeOptions();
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
        executionTask = Task.Run(RunAsync);
    }

    public GameView Current => Volatile.Read(ref current);

    public IObservable<GameEvent> Events => eventStream;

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

        await executionTask.ConfigureAwait(false);
        await eventDeliveryTask.ConfigureAwait(false);
    }

    private async Task RunAsync()
    {
        var batch = new List<QueuedCommand>(options.MaximumCommandsPerBatch);

        try
        {
            await foreach (var first in mailbox.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                batch.Clear();
                batch.Add(first);

                while (batch.Count < options.MaximumCommandsPerBatch && mailbox.Reader.TryRead(out var next))
                    batch.Add(next);

                var publishedEvents = new List<GameEvent>();

                foreach (var queuedCommand in batch)
                {
                    try
                    {
                        var context = new CommandContext(
                            queuedCommand.Actor,
                            CreateEvent);

                        var result = queuedCommand.Execute(handlers, state, context);
                        if (result.IsSuccess)
                            publishedEvents.AddRange(context.PendingEvents);

                        queuedCommand.SetResult(result);
                    }
                    catch (Exception)
                    {
                        queuedCommand.SetUnexpectedFailure();
                    }
                }

                Volatile.Write(ref current, CreateView(state));

                foreach (var gameEvent in publishedEvents)
                {
                    if (!eventStream.Publish(gameEvent))
                        throw new InvalidOperationException("The game event stream is no longer accepting events.");
                }

                foreach (var queuedCommand in batch)
                    queuedCommand.CompleteAfterPublication();

                // Give other scheduled work an opportunity to run before taking another batch.
                await Task.Yield();
            }
        }
        catch (Exception exception)
        {
            while (mailbox.Reader.TryRead(out var queuedCommand))
                queuedCommand.SetException(exception);

            foreach (var queuedCommand in batch)
                queuedCommand.SetException(exception);

            throw;
        }
        finally
        {
            eventStream.Complete();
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
                    .Select(connected => connected.Id.ToString())
                    .ToImmutableArray()))
            .ToImmutableArray();

        return new GameView(gameState.Player.Money, servers);
    }

    private abstract class QueuedCommand(Actor actor)
    {
        public Actor Actor { get; } = actor;

        public abstract void Execute(
            CommandHandlerRegistry handlers,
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

        public override void Execute(
            CommandHandlerRegistry handlers,
            GameState state,
            CommandContext context)
        {
            result = handlers.Handle(command, state, context);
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
