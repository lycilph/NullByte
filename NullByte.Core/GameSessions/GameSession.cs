using Microsoft.Extensions.Logging;
using NullByte.Core.Content;
using NullByte.Core.Persistence;
using NullByte.Core.Simulation;
using NullByte.Core.Time;
using NullByte.Domain;
using NullByte.Domain.Simulation;

namespace NullByte.Core.GameSessions;

/// <summary>
/// Owns the active game state and its dedicated simulation thread.
/// </summary>
/// <remarks>
/// The live <see cref="GameState"/> is created and accessed only through the game thread.
/// Callers receive immutable snapshots rather than references to mutable domain objects.
/// </remarks>
public sealed class GameSession : IGameSession
{
    private readonly SemaphoreSlim lifecycleGate = new(1, 1);
    private readonly Lock disposalLock = new();
    private readonly TimeProvider timeProvider;
    private readonly ILoggerFactory loggerFactory;
    private readonly IGameSimulation gameSimulation;
    private readonly IGameRuntimeContentProvider contentProvider;
    private GameRuntimeContent? runtimeContent;
    private GameLoop? gameLoop;
    private GameLoop? stoppingLoop;
    private GameClock? gameClock;
    private GameState? gameState;
    private Task? stoppingTask;
    private Task? startingTask;
    private Task? disposalTask;
    private int disposed;

    public GameSession(
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        IGameRuntimeContentProvider contentProvider,
        IGameSimulation? gameSimulation = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(loggerFactory);
        ArgumentNullException.ThrowIfNull(contentProvider);

        this.timeProvider = timeProvider;
        this.loggerFactory = loggerFactory;
        this.contentProvider = contentProvider;
        this.gameSimulation = gameSimulation ?? new GameSimulation();
    }

    public async Task StartNewGameAsync(CancellationToken cancellationToken = default)
    {
        var startupCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            if (stoppingTask is not null)
                throw new InvalidOperationException("The game session is stopping.");
            if (gameLoop is not null || startingTask is not null)
                throw new InvalidOperationException("A game session is already running or starting.");

            startingTask = startupCompletion.Task;
        }
        finally
        {
            lifecycleGate.Release();
        }

        Exception? startupFailure = null;
        try
        {
            await StartCoreAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            startupFailure = exception;
            throw;
        }
        finally
        {
            await lifecycleGate.WaitAsync(CancellationToken.None);
            try
            {
                startingTask = null;
            }
            finally
            {
                lifecycleGate.Release();
            }

            if (startupFailure is null)
                startupCompletion.TrySetResult();
            else
                startupCompletion.TrySetException(startupFailure);
        }
    }

    private async Task StartCoreAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        var loadedContent = await contentProvider.LoadAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();

        var clock = new GameClock(timeProvider);
        var loop = new GameLoop(
            clock,
            new FixedTimestepAccumulator(FixedStepSimulation.DefaultFixedStep),
            elapsedTime => gameSimulation.Advance(
                gameState ?? throw new InvalidOperationException("The game state has not been created."),
                elapsedTime),
            loggerFactory.CreateLogger<GameLoop>(),
            loggerFactory.CreateLogger<FixedStepSimulation>());

        try
        {
            loop.Start();
            await loop.Started.WaitAsync(cancellationToken);
            await loop.InvokeAsync(_ =>
            {
                gameState = InitialGameStateFactory.Create(timeProvider.GetUtcNow(), loadedContent);
                return Task.CompletedTask;
            }, cancellationToken);

            await lifecycleGate.WaitAsync(CancellationToken.None);
            try
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                runtimeContent = loadedContent;
                gameClock = clock;
                gameLoop = loop;
            }
            finally
            {
                lifecycleGate.Release();
            }
        }
        catch
        {
            await loop.DisposeAsync();
            gameState = null;
            runtimeContent = null;
            throw;
        }
    }

    public Task ResetAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((loop, clock) => loop.InvokeAsync(_ =>
        {
            clock.Start();
            loop.ResetSimulationTimeline(TimeSpan.Zero);
            gameState = InitialGameStateFactory.Create(timeProvider.GetUtcNow(), runtimeContent!);
            return Task.CompletedTask;
        }, cancellationToken), cancellationToken);

    public Task PauseAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((_, clock) =>
        {
            clock.Pause();
            return Task.CompletedTask;
        }, cancellationToken);

    public Task ResumeAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((_, clock) =>
        {
            clock.Resume();
            return Task.CompletedTask;
        }, cancellationToken);

    public Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((_, clock) =>
        {
            clock.SpeedMultiplier = multiplier;
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((loop, clock) =>
        {
            var state = gameState
                ?? throw new InvalidOperationException("The game state has not been created.");

            return Task.FromResult(new GameSessionSnapshot(
                state.CreatedAt,
                state.Player.Money,
                state.Network.Servers.Count,
                clock.Elapsed,
                clock.State,
                clock.SpeedMultiplier));
        }, cancellationToken);

    public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((loop, clock) =>
        {
            var state = gameState
                ?? throw new InvalidOperationException("The game state has not been created.");

            var content = runtimeContent
                ?? throw new InvalidOperationException("The session content has not been loaded.");
            return Task.FromResult(GameSaveSnapshotMapper.Capture(
                state, loop.Scheduler.ProcessedGameTime, clock.SpeedMultiplier, content.ContentId, content.ContentVersion));
        }, cancellationToken);

    public Task RestoreSaveSnapshotAsync(
        GameSaveSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return InvokeOnGameThreadAsync((loop, clock) =>
        {
            // Check content compatibility and build the replacement before changing live state.
            var content = runtimeContent
                ?? throw new InvalidOperationException("The session content has not been loaded.");
            if (!string.Equals(snapshot.ContentId, content.ContentId, StringComparison.Ordinal) ||
                !string.Equals(snapshot.ContentVersion, content.ContentVersion, StringComparison.Ordinal))
            {
                throw new GameSaveCompatibilityException(
                    snapshot.ContentId, snapshot.ContentVersion, content.ContentId, content.ContentVersion);
            }

            var replacement = GameSaveSnapshotMapper.Restore(snapshot);
            clock.Restore(snapshot.ElapsedGameTime, snapshot.SpeedMultiplier);
            loop.ResetSimulationTimeline(snapshot.ElapsedGameTime);
            gameState = replacement;
            return Task.CompletedTask;
        }, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            Task waitTask;
            bool waitingForShutdown;
            await lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                if (startingTask is not null)
                {
                    waitTask = startingTask;
                    waitingForShutdown = false;
                }
                else if (stoppingTask is not null)
                {
                    waitTask = stoppingTask;
                    waitingForShutdown = true;
                }
                else if (gameLoop is null)
                {
                    return;
                }
                else
                {
                    var loop = gameLoop;
                    gameLoop = null;
                    stoppingLoop = loop;
                    waitTask = StopCoreAsync(loop);
                    stoppingTask = waitTask;
                    waitingForShutdown = true;
                }
            }
            finally
            {
                lifecycleGate.Release();
            }

            await waitTask.WaitAsync(cancellationToken);
            if (waitingForShutdown)
                return;
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (disposalLock)
        {
            disposalTask ??= DisposeCoreAsync();
            return new ValueTask(disposalTask);
        }
    }

    private async Task DisposeCoreAsync()
    {
        Interlocked.Exchange(ref disposed, 1);
        await StopAsync().ConfigureAwait(false);
    }

    private async Task InvokeOnGameThreadAsync(
        Func<GameLoop, GameClock, Task> operation,
        CancellationToken cancellationToken)
    {
        Task operationTask;
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            var clock = gameClock!;
            cancellationToken.ThrowIfCancellationRequested();

            // Queue while the loop reference is protected, but never hold the lifecycle gate
            // while awaiting game-thread work. A callback already on the game thread runs inline
            // so it can safely call back into the session without a nested-dispatch deadlock.
            operationTask = loop.IsGameThread
                ? operation(loop, clock)
                : loop.InvokeAsync(_ => operation(loop, clock), cancellationToken);
        }
        finally
        {
            lifecycleGate.Release();
        }

        await operationTask;
    }

    private async Task<T> InvokeOnGameThreadAsync<T>(
        Func<GameLoop, GameClock, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        Task<T> operationTask;
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            var clock = gameClock!;
            cancellationToken.ThrowIfCancellationRequested();

            operationTask = loop.IsGameThread
                ? operation(loop, clock)
                : loop.InvokeAsync(_ => operation(loop, clock), cancellationToken);
        }
        finally
        {
            lifecycleGate.Release();
        }

        return await operationTask;
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

    private GameLoop GetRunningLoop() =>
        gameLoop ?? throw new InvalidOperationException("No game session is running.");

    private async Task StopCoreAsync(GameLoop loop)
    {
        try
        {
            await loop.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (ReferenceEquals(stoppingLoop, loop))
                {
                    gameClock = null;
                    gameState = null;
                    runtimeContent = null;
                    stoppingLoop = null;
                    stoppingTask = null;
                }
            }
            finally
            {
                lifecycleGate.Release();
            }
        }
    }
}
