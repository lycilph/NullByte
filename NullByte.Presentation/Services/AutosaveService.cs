using System.Diagnostics;

namespace NullByte.Services;

/// <summary>
/// Runs periodic autosaves for the active game session and performs a final save
/// when disposed. Failed attempts are reported and do not stop later attempts.
/// </summary>
public sealed class AutosaveService : IAsyncDisposable, IAutosaveControl
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(5);

    private readonly IGameSaveCoordinator saveCoordinator;
    private readonly TimeSpan interval;
    private readonly CancellationTokenSource cancellation = new();
    private readonly SemaphoreSlim configurationChanged = new(0, 1);
    private readonly object sync = new();
    private Task? runTask;
    private DateTimeOffset? lastAutosaveAt;
    private string? lastError;
    private Exception? shutdownSaveError;
    private bool isSaving;
    private bool enablePeriodicAutosave;
    private bool saveOnShutdown;
    private bool automaticWritesBlocked;
    private bool startupRestoreAttempted;
    private int disposed;

    public AutosaveService(IGameSaveCoordinator saveCoordinator)
        : this(saveCoordinator, DefaultInterval)
    {
    }

    public AutosaveService(IGameSaveCoordinator saveCoordinator, TimeSpan interval)
    {
        ArgumentNullException.ThrowIfNull(saveCoordinator);
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval));

        this.saveCoordinator = saveCoordinator;
        this.interval = interval;
    }

    public event EventHandler? StatusChanged;

    public DateTimeOffset? LastAutosaveAt
    {
        get { lock (sync) return lastAutosaveAt; }
    }

    public string? LastError
    {
        get { lock (sync) return lastError; }
    }

    public bool IsSaving
    {
        get { lock (sync) return isSaving; }
    }

    /// <summary>The error from the final shutdown save, if that save failed.</summary>
    public Exception? ShutdownSaveError
    {
        get { lock (sync) return shutdownSaveError; }
    }

    public async Task<AutosaveRestoreResult> RestoreAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var slots = await saveCoordinator.ListAsync(cancellationToken).ConfigureAwait(false);
            lock (sync)
                startupRestoreAttempted = true;
            var autosave = slots.FirstOrDefault(slot => slot.IsAutosave);
            if (autosave is null)
            {
                lock (sync)
                    lastAutosaveAt = null;
                RaiseStatusChanged();
                return new AutosaveRestoreResult(false, null);
            }

            lock (sync)
                lastAutosaveAt = autosave.SavedAt;
            RaiseStatusChanged();

            await saveCoordinator.LoadAsync(
                NullByte.Core.Persistence.Model.GameSaveSlotNames.Autosave,
                cancellationToken).ConfigureAwait(false);
            return new AutosaveRestoreResult(true, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Trace.TraceError(
                "Could not restore the autosave. The existing autosave will be preserved: {0}",
                exception);
            lock (sync)
            {
                startupRestoreAttempted = true;
                automaticWritesBlocked = true;
                lastError = exception.Message;
            }
            RaiseStatusChanged();
            return new AutosaveRestoreResult(false, exception);
        }
    }

    /// <summary>
    /// Starts autosave management. Settings can subsequently be changed through Configure.
    /// A failed startup restore permanently blocks automatic writes for this application run.
    /// </summary>
    public void Start(bool enablePeriodicAutosave = true, bool saveOnShutdown = true)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (runTask is not null)
                return;

            this.enablePeriodicAutosave = enablePeriodicAutosave && !automaticWritesBlocked;
            this.saveOnShutdown = saveOnShutdown && !automaticWritesBlocked;
            runTask = Task.Run(() => RunAsync(cancellation.Token, readExistingAutosaveStatus: !startupRestoreAttempted));
        }

        SignalConfigurationChanged();
    }

    /// <summary>Applies autosave preferences immediately for the current application run.</summary>
    public void Configure(bool enablePeriodicAutosave, bool saveOnShutdown)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            this.enablePeriodicAutosave = enablePeriodicAutosave && !automaticWritesBlocked;
            this.saveOnShutdown = saveOnShutdown && !automaticWritesBlocked;
        }

        SignalConfigurationChanged();
        RaiseStatusChanged();
    }

    private async Task RunAsync(CancellationToken cancellationToken, bool readExistingAutosaveStatus)
    {
        if (readExistingAutosaveStatus)
        {
            try
            {
                var existingAutosave = (await saveCoordinator.ListAsync(cancellationToken).ConfigureAwait(false))
                    .FirstOrDefault(slot => slot.IsAutosave);
                if (existingAutosave is not null)
                {
                    lock (sync)
                        lastAutosaveAt = existingAutosave.SavedAt;
                    RaiseStatusChanged();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Trace.TraceError("Could not read previous autosave status: {0}", exception);
                lock (sync)
                    lastError = exception.Message;
                RaiseStatusChanged();
            }
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            bool periodicEnabled;
            lock (sync)
                periodicEnabled = enablePeriodicAutosave;

            using var iterationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var delay = Task.Delay(
                periodicEnabled ? interval : Timeout.InfiniteTimeSpan,
                iterationCancellation.Token);
            var configuration = configurationChanged.WaitAsync(iterationCancellation.Token);
            var completed = await Task.WhenAny(delay, configuration).ConfigureAwait(false);
            iterationCancellation.Cancel();

            try
            {
                await completed.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested ||
                                                     iterationCancellation.IsCancellationRequested)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;
            }

            if (cancellationToken.IsCancellationRequested)
                return;

            if (completed != delay)
                continue;

            lock (sync)
                periodicEnabled = enablePeriodicAutosave;
            if (periodicEnabled)
                await SaveAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task<Exception?> SaveAsync(CancellationToken cancellationToken)
    {
        lock (sync)
            isSaving = true;
        RaiseStatusChanged();

        Exception? error = null;
        try
        {
            await saveCoordinator.AutosaveAsync(cancellationToken).ConfigureAwait(false);
            lock (sync)
            {
                lastAutosaveAt = DateTimeOffset.UtcNow;
                lastError = null;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            error = exception;
            Trace.TraceError("Autosave failed: {0}", exception);
            lock (sync)
                lastError = exception.Message;
        }
        finally
        {
            lock (sync)
                isSaving = false;
            RaiseStatusChanged();
        }

        return error;
    }

    private void SignalConfigurationChanged()
    {
        if (configurationChanged.CurrentCount == 0)
        {
            try
            {
                configurationChanged.Release();
            }
            catch (SemaphoreFullException)
            {
                // A pending signal already guarantees the loop will re-read the settings.
            }
        }
    }

    private void RaiseStatusChanged()
    {
        var handlers = StatusChanged;
        if (handlers is null)
            return;

        foreach (var callback in handlers.GetInvocationList())
        {
            try
            {
                ((EventHandler)callback)(this, EventArgs.Empty);
            }
            catch (Exception exception)
            {
                Trace.TraceError("An autosave status subscriber failed: {0}", exception);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        cancellation.Cancel();
        SignalConfigurationChanged();
        Task? task;
        bool saveOnShutdown;
        lock (sync)
        {
            task = runTask;
            saveOnShutdown = this.saveOnShutdown;
        }

        try
        {
            if (task is not null)
                await task.ConfigureAwait(false);

            if (saveOnShutdown)
            {
                var error = await SaveAsync(CancellationToken.None).ConfigureAwait(false);
                lock (sync)
                    shutdownSaveError = error;
            }
        }
        finally
        {
            cancellation.Dispose();
            configurationChanged.Dispose();
        }
    }
}

public sealed record AutosaveRestoreResult(bool Restored, Exception? Error);
