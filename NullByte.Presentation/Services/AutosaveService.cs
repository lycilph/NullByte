using NullByte.Core.Persistence;
using System.Diagnostics;

namespace NullByte.Services;

/// <summary>
/// Runs periodic autosaves for the active game session. The first autosave occurs
/// after one full interval; failed attempts are reported and do not stop later attempts.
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

    public void Start()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (runTask is not null)
                return;

            runTask = Task.Run(() => RunAsync(cancellation.Token));
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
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
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                await SaveAsync(cancellationToken).ConfigureAwait(false);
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
        StatusChanged?.Invoke(this, EventArgs.Empty);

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
            StatusChanged?.Invoke(this, EventArgs.Empty);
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
        lock (sync)
            task = runTask;

        if (task is not null)
            await task.ConfigureAwait(false);

        cancellation.Dispose();
    }
}
