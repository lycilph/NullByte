using NullByte.Core.Contracts;
using NullByte.Presentation.Settings;
using System.IO;

namespace NullByte.Presentation.Persistence;

public sealed record AutosaveRestoreResult(IGame Game, bool Restored, Exception? Error)
{
    public bool AutomaticWritesBlocked => Error is not null;
}

/// <summary>
/// Owns the reserved autosave lifecycle: optional startup restoration, the five-minute
/// periodic save loop and the final save during orderly shutdown. Settings changes take
/// effect immediately; a failed startup restore blocks all automatic writes for this run.
/// </summary>
public sealed class AutosaveService : IDisposable
{
    public const string Slot = SaveGameService.AutosaveSlot;
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(5);

    private readonly ISaveGameService saves;
    private readonly IAutosaveSettings settings;
    private readonly IGame game;
    private readonly TimeSpan interval;
    private readonly Func<TimeSpan, CancellationToken, Task> delayAsync;
    private readonly bool automaticWritesBlocked;
    private readonly Lock gate = new();
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private CancellationTokenSource? loopCancellation;
    private Task? loopTask;
    private TaskCompletionSource<string?>? shutdownCompletion;
    private bool started;
    private bool shutdownStarted;
    private int disposed;

    public AutosaveService(
        ISaveGameService saves,
        IAutosaveSettings settings,
        IGame game,
        TimeSpan? interval = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null,
        bool automaticWritesBlocked = false)
    {
        ArgumentNullException.ThrowIfNull(saves);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(game);
        if (interval is { } configured && configured <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval), "The autosave interval must be positive.");

        this.saves = saves;
        this.settings = settings;
        this.game = game;
        this.interval = interval ?? DefaultInterval;
        this.delayAsync = delayAsync ?? Task.Delay;
        this.automaticWritesBlocked = automaticWritesBlocked;
        settings.Changed += OnSettingsChanged;
    }

    public static async Task<AutosaveRestoreResult> RestoreAsync(
        ISaveGameService saves,
        Func<IGame> createNewGame,
        bool loadOnStart,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(saves);
        ArgumentNullException.ThrowIfNull(createNewGame);

        if (!loadOnStart)
            return new AutosaveRestoreResult(createNewGame(), Restored: false, Error: null);

        try
        {
            var restored = await saves.LoadAsync(Slot, cancellationToken).ConfigureAwait(false);
            return new AutosaveRestoreResult(restored, Restored: true, Error: null);
        }
        catch (FileNotFoundException)
        {
            return new AutosaveRestoreResult(createNewGame(), Restored: false, Error: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new AutosaveRestoreResult(createNewGame(), Restored: false, exception);
        }
    }

    public void Start()
    {
        lock (gate)
        {
            if (disposed != 0 || started || shutdownStarted)
                return;

            started = true;
            if (settings.AutosaveEnabled && !automaticWritesBlocked)
                StartLoopLocked();
        }
    }

    public Task<string?> ShutdownAsync()
    {
        CancellationTokenSource? loopCancellationToCancel;
        Task? loopToAwait;
        TaskCompletionSource<string?> completion;
        lock (gate)
        {
            if (shutdownCompletion is not null)
                return shutdownCompletion.Task;

            shutdownStarted = true;
            settings.Changed -= OnSettingsChanged;
            loopCancellationToCancel = loopCancellation;
            loopToAwait = loopTask;
            loopCancellation = null;
            loopTask = null;
            completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            shutdownCompletion = completion;
        }

        _ = CompleteShutdownAsync(loopCancellationToCancel, loopToAwait, completion);
        return completion.Task;
    }

    public void Dispose()
    {
        CancellationTokenSource? loopCancellationToCancel;
        lock (gate)
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            settings.Changed -= OnSettingsChanged;
            loopCancellationToCancel = loopCancellation;
            loopCancellation = null;
            loopTask = null;
        }

        loopCancellationToCancel?.Cancel();
    }

    private async Task CompleteShutdownAsync(
        CancellationTokenSource? loopCancellationToCancel,
        Task? loopToAwait,
        TaskCompletionSource<string?> completion)
    {
        string? error = null;
        try
        {
            loopCancellationToCancel?.Cancel();
            if (loopToAwait is not null)
            {
                try
                {
                    await loopToAwait.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception)
                {
                }
            }

            bool shouldSave;
            lock (gate)
                shouldSave = !automaticWritesBlocked && settings.SaveOnCloseAndLoadOnStart;

            await saveGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (shouldSave)
                    await saves.SaveAsync(game, Slot, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                error = exception.Message;
            }
            finally
            {
                saveGate.Release();
            }
        }
        catch (Exception exception)
        {
            error ??= exception.Message;
        }
        finally
        {
            completion.TrySetResult(error);
        }
    }

    private void OnSettingsChanged()
    {
        lock (gate)
        {
            if (!started || disposed != 0 || shutdownStarted || automaticWritesBlocked)
                return;

            if (settings.AutosaveEnabled)
            {
                if (loopCancellation is null)
                    StartLoopLocked();
            }
            else
            {
                loopCancellation?.Cancel();
                loopCancellation = null;
                loopTask = null;
            }
        }
    }

    private void StartLoopLocked()
    {
        var cancellation = new CancellationTokenSource();
        loopCancellation = cancellation;
        loopTask = Task.Run(async () =>
        {
            try
            {
                await RunLoopAsync(cancellation.Token).ConfigureAwait(false);
            }
            finally
            {
                cancellation.Dispose();
            }
        });
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await delayAsync(interval, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (!CanRunPeriodicSave())
                    return;

                await SavePeriodicAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private bool CanRunPeriodicSave()
    {
        lock (gate)
        {
            return started &&
                !shutdownStarted &&
                disposed == 0 &&
                !automaticWritesBlocked &&
                settings.AutosaveEnabled;
        }
    }

    private async Task SavePeriodicAsync()
    {
        if (!CanRunPeriodicSave())
            return;

        await saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!CanRunPeriodicSave())
                return;

            try
            {
                await saves.SaveAsync(game, Slot, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Failed attempts are retried on the next interval.
            }
        }
        finally
        {
            saveGate.Release();
        }
    }
}
