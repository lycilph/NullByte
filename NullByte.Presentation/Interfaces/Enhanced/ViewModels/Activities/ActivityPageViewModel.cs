using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reactive.Linq;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

/// <summary>
/// Shared lifecycle, catalog loading, selection, status and command helper for
/// the Study, Training and Crime pages.
/// </summary>
public abstract partial class ActivityPageViewModel : ObservableObject, IDisposable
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
    private string? pendingVenueId;
    private string pageStatus = string.Empty;
    private bool showingSharedStatus;

    protected ActivityPageViewModel(IGameSession session, ActivityPresenter activity, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.session = session;
        this.dispatcher = dispatcher;
        Activity = activity;
        lastRuntime = session.Active;
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public ObservableCollection<VenueViewModel> Venues { get; } = [];

    [ObservableProperty]
    public partial VenueViewModel? SelectedVenue { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInteractionBusy))]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInteractionBusy))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string ContextStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    public string StatusText => Status.Length > 0 ? Status : ContextStatus;

    public ActivityPresenter Activity { get; }

    public bool IsActive
    {
        get
        {
            lock (gate)
                return active;
        }
    }

    public bool IsInteractionBusy => IsBusy || Activity.IsBusy;

    public bool IsRunningOnThisPage =>
        Activity.HasActivity &&
        Activity.Target is { } target &&
        BelongsToPage(target);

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
                pendingVenueId = null;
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
        Activity.PropertyChanged -= OnActivityPropertyChanged;
    }

    [RelayCommand]
    private void SelectVenue(VenueViewModel? venue)
    {
        if (venue is not null)
            SelectedVenue = venue;
    }

    protected virtual void OnActivated()
    {
    }

    protected virtual void OnDeactivated()
    {
    }

    protected virtual void OnRuntimeReplaced()
    {
    }

    protected virtual void OnSharedActivityChanged(string? propertyName)
    {
    }

    protected virtual void HandleSelectedVenueChanged(VenueViewModel? venue)
    {
    }

    protected virtual void OnBusyChanged()
    {
    }

    protected abstract void ApplyCatalog(ActivityCatalogQueryResult catalog);

    protected abstract void ApplyView(GameView view);

    protected abstract bool BelongsToPage(ActivityTarget target);

    protected void SetPageStatus(string status)
    {
        pageStatus = status ?? string.Empty;
        showingSharedStatus = false;
        Status = pageStatus;
    }

    protected void SetContextStatus(string status) => ContextStatus = status ?? string.Empty;

    protected void RequestVenueSelection(string? venueId)
    {
        if (string.IsNullOrWhiteSpace(venueId))
            return;

        var existing = Venues.FirstOrDefault(venue =>
            string.Equals(venue.Id, venueId, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            pendingVenueId = null;
            SelectedVenue = existing;
            return;
        }

        pendingVenueId = venueId;
    }

    protected void SetVenues(IReadOnlyList<VenueViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        string? preferredId;
        lock (gate)
        {
            preferredId = pendingVenueId;
            pendingVenueId = null;
        }

        var previousId = SelectedVenue?.Id;
        var existing = Venues.ToDictionary(venue => venue.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = rows.Select(row => row.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Venues.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Venues[index].Id))
            {
                existing.Remove(Venues[index].Id);
                Venues.RemoveAt(index);
            }
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!existing.TryGetValue(row.Id, out var current))
            {
                current = row;
                existing[row.Id] = current;
                Venues.Insert(index, current);
            }
            else
            {
                current.Update(row);
                var currentIndex = Venues.IndexOf(current);
                if (currentIndex != index)
                    Venues.Move(currentIndex, index);
            }
        }

        var targetId = preferredId ?? previousId;
        SelectedVenue = Venues.FirstOrDefault(venue =>
            string.Equals(venue.Id, targetId, StringComparison.OrdinalIgnoreCase)) ?? Venues.FirstOrDefault();
    }

    protected async Task StartAsync<TResult>(
        ICommand<TResult> command,
        string? successStatus = null,
        string? failureFallback = null)
    {
        ArgumentNullException.ThrowIfNull(command);

        long expectedGeneration;
        long token;
        IGame runtime;
        lock (gate)
        {
            if (disposed || !active || IsBusy || Activity.IsBusy)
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
            PostCommand(token, expectedGeneration, runtime, () =>
            {
                SetPageStatus(exception.Message);
            });
            return;
        }

        PostCommand(token, expectedGeneration, runtime, () =>
        {
            if (!result.IsSuccess)
            {
                SetPageStatus(result.Message ?? failureFallback ?? "The activity command was rejected.");
                return;
            }

            SetPageStatus(successStatus ?? string.Empty);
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
                var catalog = await session.QueryAsync(new GetActivityCatalogQuery()).ConfigureAwait(false);
                PostLoad(expectedGeneration, runtime, () => ApplyCatalog(catalog));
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

    private void PostLoad(long expectedGeneration, IGame runtime, Action apply)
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

    protected virtual void OnGameEvent(GameEvent gameEvent)
    {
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
                pendingVenueId = null;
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

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityPresenter.Status))
        {
            UpdateSharedStatus();
            return;
        }

        if (e.PropertyName is not (nameof(ActivityPresenter.IsBusy)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.IsBlocking)
            or nameof(ActivityPresenter.Target)))
        {
            return;
        }

        if (e.PropertyName is nameof(ActivityPresenter.HasActivity) or nameof(ActivityPresenter.Target))
            OnPropertyChanged(nameof(IsRunningOnThisPage));

        OnSharedActivityChanged(e.PropertyName);
        OnPropertyChanged(nameof(IsInteractionBusy));
        OnBusyChanged();
    }

    private void UpdateSharedStatus()
    {
        if (Activity.Status.Length > 0)
        {
            showingSharedStatus = true;
            Status = Activity.Status;
        }
        else if (showingSharedStatus)
        {
            showingSharedStatus = false;
            Status = pageStatus;
        }
    }

    partial void OnSelectedVenueChanged(VenueViewModel? value)
    {
        foreach (var venue in Venues)
            venue.IsSelected = ReferenceEquals(venue, value);

        HandleSelectedVenueChanged(value);
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(StatusText));

    partial void OnIsBusyChanged(bool value) => OnBusyChanged();
}
