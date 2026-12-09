using System.Diagnostics;

namespace NullByte.Services;

/// <summary>
/// Runs periodic autosaves for the active game session and performs a final save
/// when disposed. Failed attempts are reported and do not stop later attempts.
/// </summary>
public sealed class AutosaveService : IAsyncDisposable, IAutosaveStatus
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(5);

    private readonly IGameSaveCoordinator saveCoordinator;
    private readonly TimeSpan interval;
    private readonly CancellationTokenSource cancellation = new();
    private readonly object sync = new();
    private Task? runTask;
    private DateTimeOffset? lastAutosaveAt;
    private string? lastError;
    private bool isSaving;
    private bool saveOnShutdown;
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

    /// <summary>
    /// Restores the reserved autosave when one exists. A failed restore is returned
    /// so the application can report it and disable writes for this session.
    /// </summary>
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
                lastError = exception.Message;
            }
            RaiseStatusChanged();
            return new AutosaveRestoreResult(false, exception);
        }
    }

    /// <summary>
    /// Starts periodic autosaving and configures whether to save once more on shutdown.
    /// Disable both writes when startup restoration failed and the existing autosave must be preserved.
    /// </summary>
    public void Start(bool enablePeriodicAutosave = true, bool saveOnShutdown = true)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (runTask is not null)
                return;

            this.saveOnShutdown = saveOnShutdown;
            runTask = Task.Run(() => RunAsync(cancellation.Token, enablePeriodicAutosave, readExistingAutosaveStatus: !startupRestoreAttempted));
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken, bool enablePeriodicAutosave, bool readExistingAutosaveStatus)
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

        if (!enablePeriodicAutosave)
            return;

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                // Do not cancel a save already in progress during shutdown. Disposal
                // waits for this attempt before issuing the final save.
                await SaveAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        lock (sync)
            isSaving = true;
        RaiseStatusChanged();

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
        Task? task;
        bool saveOnShutdown;
        lock (sync)
        {
            task = runTask;
            saveOnShutdown = this.saveOnShutdown;
        }

        if (task is not null)
            await task.ConfigureAwait(false);

        if (saveOnShutdown)
            await SaveAsync(CancellationToken.None).ConfigureAwait(false);

        cancellation.Dispose();
    }
}

public sealed record AutosaveRestoreResult(bool Restored, Exception? Error);
