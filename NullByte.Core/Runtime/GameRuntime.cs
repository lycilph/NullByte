using System.Collections.Concurrent;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Views;

namespace NullByte.Core.Runtime;

/// <summary>
/// Owns the dedicated game-owner thread, the command/query mailbox and the Rx view/event
/// streams. All mutable state lives behind <see cref="GameEngine"/> on that thread.
/// </summary>
public sealed class GameRuntime : IGame, IDisposable
{
    private readonly GameLoopOptions options;
    private readonly TimeProvider timeProvider;
    private readonly GameEngine engine;
    private readonly Subject<GameView> viewSubject = new();
    private readonly Subject<GameEvent> eventSubject = new();
    private readonly IObservable<GameView> views;
    private readonly IObservable<GameEvent> events;
    private readonly ConcurrentQueue<IQueuedWork> queue = new();
    private readonly AutoResetEvent wakeSignal = new(false);
    private readonly Thread loopThread;
    private GameView currentView;
    private GameClock clock;
    private int loopThreadId;
    private int disposed;
    private volatile bool stopping;

    public GameRuntime() : this(GameLoopOptions.Default)
    {
    }

    public GameRuntime(GameLoopOptions options)
        : this(GameSetup.Starter, options)
    {
    }

    public GameRuntime(GameSetup setup)
        : this(setup, GameLoopOptions.Default)
    {
    }

    public GameRuntime(GameSetup setup, GameLoopOptions options)
        : this(setup, options, TimeProvider.System, TaskPoolScheduler.Default)
    {
    }

    internal GameRuntime(GameLoopOptions options, TimeProvider timeProvider, IScheduler scheduler)
        : this(GameSetup.Starter, options, timeProvider, scheduler)
    {
    }

    internal GameRuntime(GameSetup setup, GameLoopOptions options, TimeProvider timeProvider, IScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(scheduler);

        this.options = options;
        this.timeProvider = timeProvider;
        engine = new GameEngine(options, setup);
        views = viewSubject.ObserveOn(scheduler);
        events = eventSubject.ObserveOn(scheduler);
        currentView = engine.Current;
        clock = engine.Clock;

        loopThread = new Thread(RunLoop)
        {
            IsBackground = true,
            Name = "NullByte Game"
        };
        loopThread.Start();
    }

    public GameView Current => Volatile.Read(ref currentView);

    public IObservable<GameView> Views => views;

    public IObservable<GameEvent> Events => events;

    public GameClock Clock => Volatile.Read(ref clock);

    internal int LoopThreadId => Volatile.Read(ref loopThreadId);

    public Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<CommandResult<TResult>>(cancellationToken);

        var work = new QueuedCommand<TResult>(command, actor);
        Enqueue(work);
        return work.Task;
    }

    public Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<TResult>(cancellationToken);

        var work = new QueuedQuery<TResult>(query);
        Enqueue(work);
        return work.Task;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        stopping = true;
        wakeSignal.Set();
        loopThread.Join();

        viewSubject.OnCompleted();
        eventSubject.OnCompleted();
        viewSubject.Dispose();
        eventSubject.Dispose();
        wakeSignal.Dispose();
    }

    private void Enqueue(IQueuedWork work)
    {
        if (stopping || Volatile.Read(ref disposed) != 0)
            throw new ObjectDisposedException(nameof(GameRuntime));

        queue.Enqueue(work);
        wakeSignal.Set();
    }

    private void RunLoop()
    {
        Volatile.Write(ref loopThreadId, Environment.CurrentManagedThreadId);
        var lastTimestamp = timeProvider.GetTimestamp();

        while (!stopping)
        {
            WaitForWorkOrNextStep();
            if (stopping)
                break;

            // Elapsed time is applied at the previous speed before queued commands run,
            // so changing speed or pausing commits prior elapsed time at the old rate.
            var now = timeProvider.GetTimestamp();
            var elapsed = timeProvider.GetElapsedTime(lastTimestamp, now);
            lastTimestamp = now;
            var steps = engine.Advance(elapsed);

            var batch = DrainBatch();
            foreach (var work in batch)
            {
                try
                {
                    work.Execute(engine);
                }
                catch (Exception exception)
                {
                    work.Fail(exception);
                }
            }

            if (batch.Count > 0 || steps > 0)
                Publish(engine.Commit());
            else
                Volatile.Write(ref clock, engine.Clock);

            foreach (var work in batch)
                work.Complete();
        }
    }

    private void WaitForWorkOrNextStep()
    {
        if (!queue.IsEmpty)
            return;

        var nextStep = engine.TimeUntilNextStep;
        if (nextStep is null)
        {
            wakeSignal.WaitOne();
            return;
        }

        var timeout = nextStep.Value <= TimeSpan.Zero
            ? 0
            : (int)Math.Clamp(Math.Ceiling(nextStep.Value.TotalMilliseconds), 1, int.MaxValue);
        wakeSignal.WaitOne(timeout);
    }

    private List<IQueuedWork> DrainBatch()
    {
        var batch = new List<IQueuedWork>(Math.Min(options.MaxBatchSize, 8));
        while (batch.Count < options.MaxBatchSize && queue.TryDequeue(out var work))
            batch.Add(work);
        return batch;
    }

    private void Publish(GamePublication publication)
    {
        Volatile.Write(ref currentView, publication.View);
        Volatile.Write(ref clock, engine.Clock);

        viewSubject.OnNext(publication.View);
        foreach (var gameEvent in publication.Events)
            eventSubject.OnNext(gameEvent);
    }

    private interface IQueuedWork
    {
        void Execute(GameEngine engine);

        void Complete();

        void Fail(Exception exception);
    }

    private sealed class QueuedCommand<TResult> : IQueuedWork
    {
        private readonly ICommand<TResult> command;
        private readonly Actor actor;
        private readonly TaskCompletionSource<CommandResult<TResult>> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CommandResult<TResult>? result;

        public QueuedCommand(ICommand<TResult> command, Actor actor)
        {
            this.command = command;
            this.actor = actor;
        }

        public Task<CommandResult<TResult>> Task => completion.Task;

        public void Execute(GameEngine engine) => result = engine.ExecuteCommand(command, actor);

        public void Complete()
        {
            if (result is not null)
                completion.TrySetResult(result);
        }

        public void Fail(Exception exception) => completion.TrySetException(exception);
    }

    private sealed class QueuedQuery<TResult> : IQueuedWork
    {
        private readonly IQuery<TResult> query;
        private readonly TaskCompletionSource<TResult> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TResult? result;
        private bool hasResult;

        public QueuedQuery(IQuery<TResult> query)
        {
            this.query = query;
        }

        public Task<TResult> Task => completion.Task;

        public void Execute(GameEngine engine)
        {
            result = engine.ExecuteQuery(query);
            hasResult = true;
        }

        public void Complete()
        {
            if (hasResult)
                completion.TrySetResult(result!);
        }

        public void Fail(Exception exception) => completion.TrySetException(exception);
    }
}
