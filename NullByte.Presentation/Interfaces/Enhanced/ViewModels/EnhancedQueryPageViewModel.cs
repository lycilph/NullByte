using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

/// <summary>
/// Shared lifecycle, load coalescing, generation/runtime guards, status and command
/// helper for Enhanced query-backed pages.
/// </summary>
public abstract partial class EnhancedQueryPageViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly IDispatcher dispatcher;
    private readonly Lock gate = new();
    private ViewProjection? projection;
    private IDisposable? eventSubscription;
    private IGame lastRuntime;
    private long generation;
    private long commandToken;
    private ImmutableArray<string> lastUnlocks = [];
    private bool active;
    private bool disposed;
    private bool loadRunning;
    private bool reloadQueued;
    private string pageStatus = string.Empty;
    private bool showingSharedStatus;

    protected EnhancedQueryPageViewModel(IGameSession session, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.session = session;
        this.dispatcher = dispatcher;
        lastRuntime = session.Active;
    }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string ContextStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    public string StatusText => Status.Length > 0 ? Status : ContextStatus;

    public bool IsActive
    {
        get
        {
            lock (gate)
                return active;
        }
    }

    protected IGameSession Session => session;

    protected IDispatcher Dispatcher => dispatcher;

    protected long Generation
    {
        get
        {
            lock (gate)
                return generation;
        }
    }

    public Task ActivateAsync()
    {
        lock (gate)
        {
            if (disposed || active)
                return Task.CompletedTask;
            active = true;
            generation++;
            commandToken++;
            loadRunning = false;
            reloadQueued = false;
        }

        IsBusy = false;
        pageStatus = string.Empty;
        showingSharedStatus = false;
        Status = string.Empty;

        var runtime = session.Active;
        var runtimeChanged = false;
        lock (gate)
        {
            if (!ReferenceEquals(runtime, lastRuntime))
            {
                lastRuntime = runtime;
                runtimeChanged = true;
                ClearPendingSelection();
            }
        }

        if (runtimeChanged)
            OnRuntimeReplaced();

        lastUnlocks = session.Current.Unlocks.Unlocked;
        OnActivated();

        projection = ViewProjection.Bind(session, dispatcher, static view => view, HandleView);
        eventSubscription = session.Events.Subscribe(gameEvent =>
        {
            var eventRuntime = session.Active;
            dispatcher.Post(() =>
            {
                if (!IsCurrent(eventRuntime))
                    return;
                HandleEvent(gameEvent);
            });
        });

        RequestReload();
        return Task.CompletedTask;
    }

    public void Deactivate()
    {
        lock (gate)
        {
            if (!active)
                return;
            active = false;
            generation++;
            commandToken++;
            loadRunning = false;
            reloadQueued = false;
        }

        projection?.Dispose();
        projection = null;
        eventSubscription?.Dispose();
        eventSubscription = null;
        IsBusy = false;
        OnDeactivated();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Deactivate();
        disposed = true;
        OnDisposed();
    }

    protected virtual void OnActivated()
    {
    }

    protected virtual void OnDeactivated()
    {
    }

    protected virtual void OnDisposed()
    {
    }

    protected virtual void OnRuntimeReplaced()
    {
    }

    protected virtual void ClearPendingSelection()
    {
    }

    protected virtual bool CanSubmitCommand() => true;

    protected virtual void OnBusyStateChanged(bool value)
    {
    }

    protected virtual void OnGameEvent(GameEvent gameEvent)
    {
    }

    protected abstract Task LoadCoreAsync(long expectedGeneration, IGame runtime);

    protected abstract void ApplyView(GameView view);

    protected void SetPageStatus(string status)
    {
        pageStatus = status ?? string.Empty;
        showingSharedStatus = false;
        Status = pageStatus;
    }

    protected void SetContextStatus(string status) => ContextStatus = status ?? string.Empty;

    protected void ApplySharedStatus(string status)
    {
        if (status.Length > 0)
        {
            showingSharedStatus = true;
            Status = status;
        }
        else if (showingSharedStatus)
        {
            showingSharedStatus = false;
            Status = pageStatus;
        }
    }

    protected Task StartAsync<TResult>(
        ICommand<TResult> command,
        string? successStatus = null,
        string? failureFallback = null) =>
        SubmitAsync(command, _ => successStatus, failureFallback);

    protected Task StartAsync<TResult>(
        ICommand<TResult> command,
        Func<TResult, string> successStatus,
        string? failureFallback = null)
    {
        ArgumentNullException.ThrowIfNull(successStatus);
        return SubmitAsync(command, result => successStatus(result), failureFallback);
    }

    private async Task SubmitAsync<TResult>(
        ICommand<TResult> command,
        Func<TResult, string?> successStatus,
        string? failureFallback)
    {
        ArgumentNullException.ThrowIfNull(command);

        long expectedGeneration;
        long token;
        IGame runtime;
        lock (gate)
        {
            if (disposed || !active || IsBusy || !CanSubmitCommand())
                return;
            expectedGeneration = generation;
            token = ++commandToken;
            runtime = session.Active;
        }

        IsBusy = true;
        SetPageStatus(string.Empty);

        CommandResult<TResult> result;
        try
        {
            result = await session.SendAsync(command, Actor.Ui).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            PostCommand(token, expectedGeneration, runtime, () => SetPageStatus(exception.Message));
            return;
        }

        PostCommand(token, expectedGeneration, runtime, () =>
        {
            if (!result.IsSuccess)
            {
                SetPageStatus(result.Message ?? failureFallback ?? "The activity command was rejected.");
                return;
            }

            SetPageStatus(successStatus(result.Value!) ?? string.Empty);
            RequestReload();
        });
    }

    protected void RequestReload()
    {
        if (disposed)
            return;

        lock (gate)
        {
            if (!active || disposed)
                return;
            if (loadRunning)
            {
                reloadQueued = true;
                return;
            }

            loadRunning = true;
        }

        _ = RunLoadLoopAsync();
    }

    protected void InvalidateLoads(bool resetBusy)
    {
        lock (gate)
        {
            generation++;
            if (resetBusy)
                commandToken++;
        }

        if (resetBusy)
            IsBusy = false;
    }

    protected void PostLoad(long expectedGeneration, IGame runtime, Action apply)
    {
        dispatcher.Post(() =>
        {
            lock (gate)
            {
                if (!active || disposed || expectedGeneration != generation || !ReferenceEquals(runtime, session.Active))
                    return;
            }

            apply();
        });
    }

    private async Task RunLoadLoopAsync()
    {
        while (true)
        {
            long expectedGeneration;
            IGame runtime;
            lock (gate)
            {
                if (!active || disposed)
                {
                    loadRunning = false;
                    return;
                }

                reloadQueued = false;
                expectedGeneration = generation;
                runtime = session.Active;
            }

            try
            {
                await LoadCoreAsync(expectedGeneration, runtime).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                PostLoad(expectedGeneration, runtime, () => SetPageStatus(exception.Message));
            }

            lock (gate)
            {
                if (!active || disposed)
                {
                    loadRunning = false;
                    return;
                }

                if (!reloadQueued && expectedGeneration == generation)
                {
                    loadRunning = false;
                    return;
                }
            }
        }
    }

    private void PostCommand(long token, long expectedGeneration, IGame runtime, Action apply)
    {
        dispatcher.Post(() =>
        {
            if (disposed || token != Volatile.Read(ref commandToken))
                return;

            var isActive = IsActive;
            if (!isActive)
                return;

            IsBusy = false;
            if (expectedGeneration != Generation || !ReferenceEquals(runtime, session.Active))
                return;

            apply();
        });
    }

    private bool IsCurrent(IGame runtime)
    {
        lock (gate)
            return active && !disposed && ReferenceEquals(runtime, session.Active);
    }

    private void HandleEvent(GameEvent gameEvent)
    {
        OnGameEvent(gameEvent);
        switch (gameEvent)
        {
            case ActivityStarted:
            case ActivityStopped:
            case SkillLevelGained:
                if (gameEvent is ActivityStopped { Reason: ActivityStopReason.InsufficientFunds })
                    SetPageStatus("The activity stopped because you could not afford to continue.");
                RequestReload();
                break;

            case PrestigeCompleted:
                InvalidateLoads(resetBusy: true);
                RequestReload();
                break;
        }
    }

    private void HandleView(GameView view)
    {
        var runtime = session.Active;
        var runtimeChanged = false;
        lock (gate)
        {
            if (!active || disposed)
                return;
            if (!ReferenceEquals(runtime, lastRuntime))
            {
                lastRuntime = runtime;
                ClearPendingSelection();
                runtimeChanged = true;
                generation++;
                commandToken++;
            }
        }

        if (runtimeChanged)
        {
            IsBusy = false;
            OnRuntimeReplaced();
        }

        var unlocks = view.Unlocks.Unlocked;
        var unlocksChanged = !unlocks.SequenceEqual(lastUnlocks, StringComparer.Ordinal);
        if (unlocksChanged)
        {
            lastUnlocks = unlocks;
            lock (gate)
                generation++;
        }

        ApplyView(view);

        if (runtimeChanged || unlocksChanged)
            RequestReload();
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(StatusText));

    partial void OnContextStatusChanged(string value) => OnPropertyChanged(nameof(StatusText));

    partial void OnIsBusyChanged(bool value) => OnBusyStateChanged(value);
}
