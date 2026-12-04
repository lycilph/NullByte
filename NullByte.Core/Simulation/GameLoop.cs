using System.Collections.Concurrent;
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
    private readonly ConcurrentDictionary<long, Action<Exception>> pendingInvocations = new();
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

    public bool IsRunning =>
        startedSource.Task.IsCompletedSuccessfully &&
        !stopSource.IsCancellationRequested &&
        !completionSource.Task.IsCompleted;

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

        return InvokeAsync<object?>(async () =>
        {
            await callback();
            return null;
        }, cancellationToken);
    }

    public Task<T> InvokeAsync<T>(Func<Task<T>> callback, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsRunning)
        {
            throw new InvalidOperationException("The game loop must be running before work can be invoked.");
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        var invocationId = Interlocked.Increment(ref nextInvocationId);
        pendingInvocations[invocationId] = exception =>
        {
            if (exception is OperationCanceledException canceled)
            {
                completion.TrySetCanceled(canceled.CancellationToken);
            }
            else
            {
                completion.TrySetException(exception);
            }
        };

        try
        {
            synchronizationContext.Post(
                _ => _ = ExecuteAsync(callback, completion, invocationId, registration),
                null);
            workAvailable.Set();
        }
        catch
        {
            pendingInvocations.TryRemove(invocationId, out _);
            registration.Dispose();
            throw;
        }

        return completion.Task;
    }

    public void RequestStop()
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            return;
        }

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
        {
            throw new InvalidOperationException("The game loop cannot be disposed from the game thread.");
        }

        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        RequestStopCore();

        try
        {
            await Completion.ConfigureAwait(false);
        }
        finally
        {
            workAvailable.Dispose();
            stopSource.Dispose();
        }
    }

    private async Task ExecuteAsync<T>(
        Func<Task<T>> callback,
        TaskCompletionSource<T> completion,
        long invocationId,
        CancellationTokenRegistration registration)
    {
        try
        {
            if (!completion.Task.IsCompleted)
            {
                completion.TrySetResult(await callback());
            }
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
            registration.Dispose();
        }
    }

    private void Run()
    {
        Exception? failure = null;

        try
        {
            synchronizationContext.BindToCurrentThread();
            clock.Start();
            simulationLoop.Update();
            startedSource.TrySetResult();

            while (!stopSource.IsCancellationRequested)
            {
                Tick();
                workAvailable.WaitOne(TickInterval);
            }

            // Give already-queued work one final batch before shutdown.
            Tick();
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
                scheduler.Complete();
            }

            FailPendingInvocations(failure ?? new OperationCanceledException("The game loop has stopped."));
            synchronizationContext.Complete();
            clock.Stop();
            if (synchronizationContext.IsBound)
            {
                synchronizationContext.Release();
            }
        }

        if (failure is null)
        {
            completionSource.TrySetResult();
        }
        else
        {
            startedSource.TrySetException(failure);
            completionSource.TrySetException(failure);
        }
    }

    private void FailPendingInvocations(Exception exception)
    {
        foreach (var invocation in pendingInvocations.ToArray())
        {
            if (pendingInvocations.TryRemove(invocation.Key, out var fail))
            {
                fail(exception);
            }
        }
    }

    private void Tick()
    {
        scheduler.Update();
        simulationLoop.Update();

        try
        {
            synchronizationContext.DrainBatch();
        }
        catch (AggregateException exception)
        {
            foreach (var innerException in exception.InnerExceptions)
            {
                logger.LogError(innerException, "An asynchronous game-thread operation failed.");
            }
        }
    }
}
