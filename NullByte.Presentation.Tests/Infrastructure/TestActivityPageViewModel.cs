using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class TestActivityPageViewModel : ActivityPageViewModel
{
    private readonly Lock waiterGate = new();
    private readonly List<(int Count, TaskCompletionSource Completion)> catalogWaiters = [];

    public TestActivityPageViewModel(IGameSession session, ActivityPresenter activity, IDispatcher dispatcher)
        : base(session, activity, dispatcher)
    {
    }

    public int CatalogCount { get; private set; }

    public int ViewCount { get; private set; }

    public int RuntimeResetCount { get; private set; }

    public ActivityCatalogQueryResult? LastCatalog { get; private set; }

    public GameView? LastView { get; private set; }

    public void RequestVenue(string? venueId) => RequestVenueSelection(venueId);

    public void Reload() => RequestReload();

    public void SetStatus(string status) => SetPageStatus(status);

    public Task SubmitAsync<TResult>(ICommand<TResult> command) => StartAsync(command);

    public Task WaitForCatalogCountAsync(int count)
    {
        lock (waiterGate)
        {
            if (CatalogCount >= count)
                return Task.CompletedTask;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            catalogWaiters.Add((count, completion));
            return completion.Task;
        }
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        LastCatalog = catalog;
        CatalogCount++;
        SetVenues(catalog.Facilities
            .Select(facility => new VenueViewModel(facility.Id, facility.Name, facility.Detail()))
            .ToArray());

        List<TaskCompletionSource> completed;
        lock (waiterGate)
        {
            completed = catalogWaiters
                .Where(waiter => CatalogCount >= waiter.Count)
                .Select(waiter => waiter.Completion)
                .ToList();
            catalogWaiters.RemoveAll(waiter => CatalogCount >= waiter.Count);
        }
        foreach (var completion in completed)
            completion.TrySetResult();
    }

    protected override void ApplyView(GameView view)
    {
        LastView = view;
        ViewCount++;
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Study;

    protected override void OnRuntimeReplaced() => RuntimeResetCount++;
}

internal static class FacilityQueryResultTestExtensions
{
    public static string Detail(this FacilityQueryResult facility) => $"{facility.ExperienceMultiplier}×";
}
