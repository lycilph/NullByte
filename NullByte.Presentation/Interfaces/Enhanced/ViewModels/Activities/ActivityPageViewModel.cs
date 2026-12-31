using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

/// <summary>
/// Shared page behaviour for activity-backed pages (Study, Training, Crime, Work and Factions).
/// </summary>
public abstract partial class ActivityPageViewModel : EnhancedQueryPageViewModel
{
    private string? pendingVenueId;

    protected ActivityPageViewModel(IGameSession session, ActivityPresenter activity, IDispatcher dispatcher)
        : base(session, dispatcher)
    {
        ArgumentNullException.ThrowIfNull(activity);
        Activity = activity;
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public ObservableCollection<VenueViewModel> Venues { get; } = [];

    [ObservableProperty]
    public partial VenueViewModel? SelectedVenue { get; set; }

    public ActivityPresenter Activity { get; }

    public bool IsInteractionBusy => IsBusy || Activity.IsBusy;

    public bool IsRunningOnThisPage =>
        Activity.HasActivity &&
        Activity.Target is { } target &&
        BelongsToPage(target);

    protected override bool CanSubmitCommand() => !Activity.IsBusy;

    protected override void ClearPendingSelection() => pendingVenueId = null;

    protected override void OnDisposed() => Activity.PropertyChanged -= OnActivityPropertyChanged;

    protected override async Task LoadCoreAsync(long expectedGeneration, IGame runtime)
    {
        var catalog = await Session.QueryAsync(new GetActivityCatalogQuery()).ConfigureAwait(false);
        PostLoad(expectedGeneration, runtime, () => ApplyCatalog(catalog));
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

    protected abstract bool BelongsToPage(ActivityTarget target);

    protected override void OnBusyStateChanged(bool value)
    {
        OnPropertyChanged(nameof(IsInteractionBusy));
        OnBusyChanged();
    }

    [RelayCommand]
    private void SelectVenue(VenueViewModel? venue)
    {
        if (venue is not null)
            SelectedVenue = venue;
    }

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
        var preferredId = pendingVenueId;
        pendingVenueId = null;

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

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityPresenter.Status))
        {
            ApplySharedStatus(Activity.Status);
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

    partial void OnSelectedVenueChanged(VenueViewModel? value)
    {
        foreach (var venue in Venues)
            venue.IsSelected = ReferenceEquals(venue, value);

        HandleSelectedVenueChanged(value);
    }
}
