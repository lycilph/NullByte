using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.Settings;

/// <summary>
/// Owns the autosave and startup/shutdown persistence preferences. Writes are serialized
/// off the caller through one background writer and update only their own fields so they
/// cannot overwrite the interface preference.
/// </summary>
public sealed class AutosaveSettingsService : IAutosaveSettings, IDisposable
{
    private readonly ISettingsService settings;
    private readonly IDispatcher dispatcher;
    private readonly Lock gate = new();
    private Task writeTail = Task.CompletedTask;
    private bool autosaveEnabled;
    private bool saveOnCloseAndLoadOnStart;
    private int disposed;

    public AutosaveSettingsService(ISettingsService settings, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.settings = settings;
        this.dispatcher = dispatcher;

        var current = settings.Load();
        autosaveEnabled = current.AutosaveEnabled;
        saveOnCloseAndLoadOnStart = current.SaveOnCloseAndLoadOnStart;
    }

    public bool AutosaveEnabled
    {
        get
        {
            lock (gate)
                return autosaveEnabled;
        }
    }

    public bool SaveOnCloseAndLoadOnStart
    {
        get
        {
            lock (gate)
                return saveOnCloseAndLoadOnStart;
        }
    }

    public event Action? Changed;

    public Task<AutosaveSettingsResult> SetAutosaveEnabledAsync(bool enabled) =>
        SetAsync(enabled, autosave: true);

    public Task<AutosaveSettingsResult> SetSaveOnCloseAndLoadOnStartAsync(bool enabled) =>
        SetAsync(enabled, autosave: false);

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed != 0)
                return;
            disposed = 1;
        }

        Changed = null;
    }

    private Task<AutosaveSettingsResult> SetAsync(bool enabled, bool autosave)
    {
        Task<Exception?> write;
        lock (gate)
        {
            if (disposed != 0)
                return Task.FromResult(AutosaveSettingsResult.Rejected("Autosave settings are no longer available."));

            var current = autosave ? autosaveEnabled : saveOnCloseAndLoadOnStart;
            if (current == enabled)
                return Task.FromResult(AutosaveSettingsResult.Success());

            write = ScheduleWriteLocked(enabled, autosave);
        }

        return CompleteSetAsync(write);
    }

    private async Task<AutosaveSettingsResult> CompleteSetAsync(Task<Exception?> write)
    {
        var error = await write.ConfigureAwait(false);
        return error is null
            ? AutosaveSettingsResult.Success()
            : AutosaveSettingsResult.Rejected($"Unable to save autosave settings: {error.Message}");
    }

    private Task<Exception?> ScheduleWriteLocked(bool enabled, bool autosave)
    {
        var completion = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = writeTail;
        writeTail = previous.ContinueWith(
            _ => Persist(enabled, autosave, completion),
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
        return completion.Task;
    }

    private void Persist(bool enabled, bool autosave, TaskCompletionSource<Exception?> completion)
    {
        try
        {
            if (autosave)
            {
                settings.Update(current => current with { AutosaveEnabled = enabled });
            }
            else
            {
                settings.Update(current => current with { SaveOnCloseAndLoadOnStart = enabled });
            }

            var changed = false;
            lock (gate)
            {
                if (disposed != 0)
                {
                    completion.TrySetResult(null);
                    return;
                }

                if (autosave)
                {
                    changed = autosaveEnabled != enabled;
                    autosaveEnabled = enabled;
                }
                else
                {
                    changed = saveOnCloseAndLoadOnStart != enabled;
                    saveOnCloseAndLoadOnStart = enabled;
                }
            }

            completion.TrySetResult(null);
            if (changed)
                RaiseChanged();
        }
        catch (Exception exception)
        {
            completion.TrySetResult(exception);
        }
    }

    private void RaiseChanged() =>
        dispatcher.Post(() =>
        {
            if (Volatile.Read(ref disposed) == 0)
                Changed?.Invoke();
        });
}
