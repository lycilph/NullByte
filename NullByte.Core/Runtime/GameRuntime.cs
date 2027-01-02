using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Persistence;
using NullByte.Core.Views;
using System.Collections.Concurrent;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Reactive.Subjects;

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

    public GameRuntime(GameSetup setup)
        : this(setup, GameLoopOptions.Default)
    {
    }

    public GameRuntime(GameSetup setup, GameLoopOptions options)
        : this(setup, options, TimeProvider.System, TaskPoolScheduler.Default)
    {
    }

    public GameRuntime(GameSetup setup, GameLoopOptions options, GameSnapshot snapshot)
        : this(setup, options, snapshot, TimeProvider.System, TaskPoolScheduler.Default)
    {
    }

    internal GameRuntime(GameSetup setup, GameLoopOptions options, TimeProvider timeProvider, IScheduler scheduler)
        : this(setup, options, null, false, timeProvider, scheduler)
    {
    }

    internal GameRuntime(
        GameSetup setup,
        GameLoopOptions options,
        GameSnapshot snapshot,
        TimeProvider timeProvider,
        IScheduler scheduler)
        : this(setup, options, snapshot, true, timeProvider, scheduler)
    {
    }

    private GameRuntime(
        GameSetup setup,
        GameLoopOptions options,
        GameSnapshot? snapshot,
        bool restore,
        TimeProvider timeProvider,
        IScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(scheduler);

        this.options = options;
        this.timeProvider = timeProvider;
        engine = restore
            ? new GameEngine(options, setup, snapshot ?? throw new ArgumentNullException(nameof(snapshot)), timeProvider)
            : new GameEngine(options, setup, timeProvider);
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
        ObjectDisposedException.ThrowIf(stopping || Volatile.Read(ref disposed) != 0, nameof(GameRuntime));

        queue.Enqueue(work);
        wakeSignal.Set();
    }

    private void RunLoop()
    {
        Volatile.Write(ref loopThreadId, Environment.CurrentManagedThreadId);
        var lastTimestamp = timeProvider.GetTimestamp();
        var monitor = options.Monitor;

        // Work done by command-only iterations, charged to the next iteration that steps.
        var unrecordedWork = TimeSpan.Zero;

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
            var speed = engine.Clock.Speed;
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

            // No steps are due while paused, so work done then belongs to no tick.
            if (monitor is not { IsEnabled: true } || engine.TimeUntilNextStep is null)
            {
                unrecordedWork = TimeSpan.Zero;
                continue;
            }

            unrecordedWork += timeProvider.GetElapsedTime(now);
            if (steps > 0)
            {
                monitor.Record(unrecordedWork, options.FixedStep * (steps / speed), steps, engine.LastDroppedTime);
                unrecordedWork = TimeSpan.Zero;
            }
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

    private sealed class QueuedCommand<TResult>(ICommand<TResult> command, Actor actor) : IQueuedWork
    {
        private readonly ICommand<TResult> command = command;
        private readonly Actor actor = actor;
        private readonly TaskCompletionSource<CommandResult<TResult>> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CommandResult<TResult>? result;

        public Task<CommandResult<TResult>> Task => completion.Task;

        public void Execute(GameEngine engine) => result = engine.ExecuteCommand(command, actor);

        public void Complete()
        {
            if (result is not null)
                completion.TrySetResult(result);
        }

        public void Fail(Exception exception) => completion.TrySetException(exception);
    }

    private sealed class QueuedQuery<TResult>(IQuery<TResult> query) : IQueuedWork
    {
        private readonly IQuery<TResult> query = query;
        private readonly TaskCompletionSource<TResult> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TResult? result;
        private bool hasResult;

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
