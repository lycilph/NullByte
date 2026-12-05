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
    private GameClock? gameClock;
    private GameState? gameState;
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
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            if (gameLoop is not null)
                throw new InvalidOperationException("A game session is already running.");

            var loadedContent = await contentProvider.LoadAsync(cancellationToken);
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

                runtimeContent = loadedContent;
                gameClock = clock;
                gameLoop = loop;
            }
            catch
            {
                await loop.DisposeAsync();
                gameState = null;
                runtimeContent = null;
                throw;
            }
        }
        finally
        {
            lifecycleGate.Release();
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
        InvokeOnGameThreadAsync((loop, clock) => loop.InvokeAsync(_ =>
        {
            clock.Pause();
            return Task.CompletedTask;
        }, cancellationToken), cancellationToken);

    public Task ResumeAsync(CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((loop, clock) => loop.InvokeAsync(_ =>
        {
            clock.Resume();
            return Task.CompletedTask;
        }, cancellationToken), cancellationToken);

    public Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default) =>
        InvokeOnGameThreadAsync((loop, clock) => loop.InvokeAsync(_ =>
        {
            clock.SpeedMultiplier = multiplier;
            return Task.CompletedTask;
        }, cancellationToken), cancellationToken);

    public async Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            var clock = gameClock!;
            return await loop.InvokeAsync(_ =>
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
        }
        finally
        {
            lifecycleGate.Release();
        }
    }

    public async Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            var clock = gameClock!;
            return await loop.InvokeAsync(_ =>
            {
                var state = gameState
                    ?? throw new InvalidOperationException("The game state has not been created.");

                var content = runtimeContent
                    ?? throw new InvalidOperationException("The session content has not been loaded.");
                return Task.FromResult(GameSaveSnapshotMapper.Capture(
                    state, loop.Scheduler.ProcessedGameTime, clock.SpeedMultiplier, content.ContentId, content.ContentVersion));
            }, cancellationToken);
        }
        finally
        {
            lifecycleGate.Release();
        }
    }

    public async Task RestoreSaveSnapshotAsync(
        GameSaveSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            var clock = gameClock!;
            await loop.InvokeAsync(_ =>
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
        finally
        {
            lifecycleGate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            await StopCoreAsync();
        }
        finally
        {
            lifecycleGate.Release();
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

        await lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            lifecycleGate.Release();
        }
    }

    private async Task InvokeOnGameThreadAsync(
        Func<GameLoop, GameClock, Task> operation,
        CancellationToken cancellationToken)
    {
        await lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            var loop = GetRunningLoop();
            await operation(loop, gameClock!);
        }
        finally
        {
            lifecycleGate.Release();
        }
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

    private GameLoop GetRunningLoop() =>
        gameLoop ?? throw new InvalidOperationException("No game session is running.");

    private async Task StopCoreAsync()
    {
        var loop = gameLoop;
        if (loop is null)
            return;

        gameLoop = null;
        await loop.DisposeAsync().ConfigureAwait(false);
        gameClock = null;
        gameState = null;
        runtimeContent = null;
    }
}
