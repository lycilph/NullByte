using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NullByte.Core.Threading;
using NullByte.Core.Time;

namespace NullByte.Core.Simulation;

/// <summary>
/// Owns a dedicated thread for simulation updates and asynchronous game-thread work.
/// </summary>
public sealed class GameLoop : IGameThread, IAsyncDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan ShutdownGracePeriod = TimeSpan.FromSeconds(5);

    private readonly GameClock clock;
    private readonly FixedStepSimulation simulationLoop;
    private readonly GameSynchronizationContext synchronizationContext;
    private readonly ILogger<GameLoop> logger;
    private readonly ILogger<FixedStepSimulation> simulationLogger;
    private readonly GameScheduler scheduler;
    private readonly CancellationTokenSource stopSource = new();
    private readonly TaskCompletionSource startedSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly AutoResetEvent workAvailable = new(false);
    private readonly Thread thread;
    private readonly ConcurrentDictionary<long, PendingInvocation> pendingInvocations = new();
    private long nextInvocationId;
    private int startClaimed;
    private int disposed;

    public GameLoop(
        GameClock clock,
        FixedTimestepAccumulator accumulator,
        Action<TimeSpan> advanceSimulation,
        ILogger<GameLoop>? logger = null,
        ILogger<FixedStepSimulation>? simulationLogger = null,
        int maxStepsPerUpdate = 5)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(accumulator);
        ArgumentNullException.ThrowIfNull(advanceSimulation);

        this.clock = clock;
        this.logger = logger ?? NullLogger<GameLoop>.Instance;
        this.simulationLogger = simulationLogger ?? NullLogger<FixedStepSimulation>.Instance;
        synchronizationContext = new GameSynchronizationContext();
        simulationLoop = new FixedStepSimulation(
            clock,
            accumulator,
            advanceSimulation,
            maxStepsPerUpdate: maxStepsPerUpdate,
            logger: this.simulationLogger);
        scheduler = new GameScheduler(clock, synchronizationContext.VerifyAccess);
        thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "NullByte Game Thread"
        };
    }

    public bool IsGameThread => synchronizationContext.IsGameThread;
    public bool IsRunning => startedSource.Task.IsCompletedSuccessfully &&
        !stopSource.IsCancellationRequested && !completionSource.Task.IsCompleted;
    public Task Started => startedSource.Task;
    public GameScheduler Scheduler => scheduler;
    public Task Completion => completionSource.Task;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref startClaimed, 1) != 0)
        {
            throw new InvalidOperationException("The game loop can only be started once.");
        }
        thread.Start();
    }

    public Task InvokeAsync(Func<Task> callback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return InvokeAsync(_ => callback(), cancellationToken);
    }

    public Task InvokeAsync(Func<CancellationToken, Task> callback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return InvokeAsync<object?>(async token => { await callback(token); return null; }, cancellationToken);
    }

    public Task<T> InvokeAsync<T>(Func<Task<T>> callback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return InvokeAsync(_ => callback(), cancellationToken);
    }

    public Task<T> InvokeAsync<T>(Func<CancellationToken, Task<T>> callback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsRunning)
        {
            throw new InvalidOperationException("The game loop must be running before work can be invoked.");
        }

        var invocationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var invocationId = Interlocked.Increment(ref nextInvocationId);
        var pending = new PendingInvocation(invocationCancellation, exception =>
        {
            if (exception is OperationCanceledException canceled)
                completion.TrySetCanceled(canceled.CancellationToken);
            else
                completion.TrySetException(exception);
        });
        pendingInvocations[invocationId] = pending;

        try
        {
            synchronizationContext.Post(
                _ => _ = ExecuteAsync(callback, completion, invocationId, pending),
                null);
            workAvailable.Set();
        }
        catch
        {
            pendingInvocations.TryRemove(invocationId, out _);
            pending.Dispose();
            throw;
        }

        return completion.Task;
    }

    public void RequestStop()
    {
        if (Volatile.Read(ref disposed) == 0)
            RequestStopCore();
    }

    private void RequestStopCore()
    {
        stopSource.Cancel();
        workAvailable.Set();
        if (Interlocked.CompareExchange(ref startClaimed, 1, 0) == 0)
        {
            startedSource.TrySetCanceled();
            completionSource.TrySetResult();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (IsGameThread)
            throw new InvalidOperationException("The game loop cannot be disposed from the game thread.");
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        RequestStopCore();
        try { await Completion.ConfigureAwait(false); }
        finally
        {
            workAvailable.Dispose();
            stopSource.Dispose();
        }
    }

    private async Task ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> callback,
        TaskCompletionSource<T> completion,
        long invocationId,
        PendingInvocation pending)
    {
        try
        {
            pending.Cancellation.Token.ThrowIfCancellationRequested();
            var result = await callback(pending.Cancellation.Token);
            pending.Cancellation.Token.ThrowIfCancellationRequested();
            completion.TrySetResult(result);
        }
        catch (OperationCanceledException exception)
        {
            completion.TrySetCanceled(exception.CancellationToken);
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
        finally
        {
            pendingInvocations.TryRemove(invocationId, out _);
            pending.Dispose();
        }
    }

    private void Run()
    {
        Exception? failure = null;
        try
        {
            synchronizationContext.BindToCurrentThread();
            clock.BindToCurrentThread();
            clock.Start();
            simulationLoop.Update();
            startedSource.TrySetResult();

            while (!stopSource.IsCancellationRequested)
            {
                Tick();
                workAvailable.WaitOne(TickInterval);
            }
        }
        catch (Exception exception)
        {
            failure = exception;
            logger.LogCritical(exception, "The game thread terminated unexpectedly.");
        }
        finally
        {
            if (synchronizationContext.IsBound)
            {
                // Stop accepting new delays, cancel all running callbacks, and keep pumping
                // continuations so their finally blocks and cancellation handlers can run.
                scheduler.Complete();
                CancelPendingInvocations();
                DrainShutdownWork();

                FailPendingInvocations(failure ?? new OperationCanceledException("The game loop has stopped."));
                synchronizationContext.Complete();
                clock.Stop();
                synchronizationContext.Release();
            }
        }

        if (failure is null)
            completionSource.TrySetResult();
        else
        {
            startedSource.TrySetException(failure);
            completionSource.TrySetException(failure);
        }
    }

    private void CancelPendingInvocations()
    {
        foreach (var invocation in pendingInvocations.Values)
        {
            try { invocation.Cancellation.Cancel(); }
            catch (AggregateException exception)
            {
                logger.LogError(exception, "A game-thread callback threw while handling cancellation.");
            }
        }
    }

    private void DrainShutdownWork()
    {
        var timer = Stopwatch.StartNew();
        while (!pendingInvocations.IsEmpty && timer.Elapsed < ShutdownGracePeriod)
        {
            try
            {
                synchronizationContext.DrainBatch();
            }
            catch (AggregateException exception)
            {
                foreach (var innerException in exception.InnerExceptions)
                    logger.LogError(innerException, "An asynchronous game-thread operation failed during shutdown.");
            }

            if (!pendingInvocations.IsEmpty)
                workAvailable.WaitOne(TimeSpan.FromMilliseconds(1));
        }

        if (!pendingInvocations.IsEmpty)
        {
            logger.LogWarning(
                "Game-thread shutdown grace period elapsed with {PendingInvocationCount} callback(s) still running.",
                pendingInvocations.Count);
        }
    }

    private void FailPendingInvocations(Exception exception)
    {
        foreach (var invocation in pendingInvocations.ToArray())
        {
            if (pendingInvocations.TryRemove(invocation.Key, out var pending))
            {
                pending.Fail(exception);
                pending.Dispose();
            }
        }
    }

    private void Tick()
    {
        scheduler.Update();
        simulationLoop.Update();
        try { synchronizationContext.DrainBatch(); }
        catch (AggregateException exception)
        {
            foreach (var innerException in exception.InnerExceptions)
                logger.LogError(innerException, "An asynchronous game-thread operation failed.");
        }
    }

    private sealed class PendingInvocation(CancellationTokenSource cancellation, Action<Exception> fail) : IDisposable
    {
        public CancellationTokenSource Cancellation { get; } = cancellation;
        public Action<Exception> Fail { get; } = fail;
        public void Dispose() => Cancellation.Dispose();
    }
}