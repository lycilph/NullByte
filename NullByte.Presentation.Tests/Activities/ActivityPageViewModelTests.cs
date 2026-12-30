using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class ActivityPageViewModelTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static ActivityCatalogQueryResult Catalog(params string[] facilityIds) =>
        new(
            facilityIds.Select(id => new FacilityQueryResult(
                id,
                id.ToUpperInvariant(),
                FacilityKind.University,
                1d,
                1m)).ToImmutableArray(),
            [],
            [],
            []);

    private static (FakeGame Game, GameSession Session, ActivityPresenter Activity, TestActivityPageViewModel Page, List<IDisposable> Disposables)
        Create(IDispatcher? dispatcher = null)
    {
        dispatcher ??= new ImmediateDispatcher();
        var game = new FakeGame();
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, dispatcher);
        var page = new TestActivityPageViewModel(session, activity, dispatcher);
        return (game, session, activity, page, [page, activity, session]);
    }

    [Fact]
    public async Task ActivateAsync_LoadsCatalogAndSelectsFirstVenue()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a", "b") : throw new NotSupportedException();

        await page.ActivateAsync();

        Assert.True(page.IsActive);
        Assert.Equal(1, page.CatalogCount);
        Assert.Equal(["a", "b"], page.Venues.Select(venue => venue.Id));
        Assert.Equal("a", page.SelectedVenue?.Id);
        Assert.True(page.Venues[0].IsSelected);
    }

    [Fact]
    public async Task Deactivate_QueuedResult_IsDropped()
    {
        var dispatcher = new QueuedDispatcher();
        var (game, _, _, page, disposables) = Create(dispatcher);
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();

        await page.ActivateAsync();
        Assert.Equal(0, page.CatalogCount);

        page.Deactivate();
        dispatcher.RunAll();

        Assert.Equal(0, page.CatalogCount);
        Assert.False(page.IsActive);
    }

    [Fact]
    public async Task ReloadRequestsDuringLoad_CoalesceToOneFollowUp()
    {
        var dispatcher = new ImmediateDispatcher();
        var queryStarts = 0;
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (game, session, _, page, disposables) = Create(dispatcher);
        using var _ = new DisposeAll(disposables);
        game.AsyncQueryHandler = (_, _) =>
        {
            var index = Interlocked.Increment(ref queryStarts);
            if (index == 1)
            {
                firstStarted.TrySetResult();
                return releaseFirst.Task;
            }
            if (index == 2)
            {
                secondStarted.TrySetResult();
                return releaseSecond.Task;
            }
            throw new InvalidOperationException("Unexpected third load.");
        };

        await page.ActivateAsync();
        await firstStarted.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        game.Emit(new ActivityStarted(new ActivityTarget.Study("a", "b"), ActivityMode.Focused));
        game.Emit(new ActivityStarted(new ActivityTarget.Study("a", "b"), ActivityMode.Focused));

        var appliedFirst = page.WaitForCatalogCountAsync(1);
        releaseFirst.SetResult(Catalog("a"));
        await secondStarted.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await appliedFirst.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        var appliedSecond = page.WaitForCatalogCountAsync(2);
        releaseSecond.SetResult(Catalog("b"));
        await appliedSecond.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(2, queryStarts);
        Assert.Equal(2, page.CatalogCount);
        Assert.Equal("b", page.SelectedVenue?.Id);
    }

    [Fact]
    public async Task PrestigeCompleted_DropsInFlightResultAndReloads()
    {
        var dispatcher = new ImmediateDispatcher();
        var queryStarts = 0;
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondResult = Catalog("fresh");
        var (game, session, _, page, disposables) = Create(dispatcher);
        using var _ = new DisposeAll(disposables);
        game.AsyncQueryHandler = (_, _) =>
        {
            var index = Interlocked.Increment(ref queryStarts);
            if (index == 1)
            {
                firstStarted.TrySetResult();
                return releaseFirst.Task;
            }
            if (index == 2)
            {
                secondStarted.TrySetResult();
                return Task.FromResult<object?>(secondResult);
            }
            throw new InvalidOperationException("Unexpected third load.");
        };

        await page.ActivateAsync();
        await firstStarted.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        game.Emit(new PrestigeCompleted(1));
        releaseFirst.SetResult(Catalog("stale"));

        await secondStarted.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await page.WaitForCatalogCountAsync(1).WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(2, queryStarts);
        Assert.Equal(1, page.CatalogCount);
        Assert.Equal("fresh", page.SelectedVenue?.Id);
    }

    [Fact]
    public async Task RuntimeReplacement_DropsInFlightResultResetsAndReloads()
    {
        var firstResult = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (game, session, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.AsyncQueryHandler = (_, _) =>
        {
            firstStarted.TrySetResult();
            return firstResult.Task;
        };

        await page.ActivateAsync();
        await firstStarted.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        var replacement = new FakeGame
        {
            QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("new") : throw new NotSupportedException()
        };
        session.Replace(replacement);
        firstResult.SetResult(Catalog("old"));

        await page.WaitForCatalogCountAsync(1).WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(1, page.RuntimeResetCount);
        Assert.Equal("new", page.SelectedVenue?.Id);
        Assert.Equal(1, page.CatalogCount);
    }

    [Fact]
    public async Task ActivationSelection_UsesPendingThenPreviousThenFirst()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a", "b") : throw new NotSupportedException();

        page.RequestVenue("b");
        await page.ActivateAsync();
        Assert.Equal("b", page.SelectedVenue?.Id);

        page.RequestVenue("b");
        var next = Catalog("a", "b");
        game.QueryHandler = query => query is GetActivityCatalogQuery ? next : throw new NotSupportedException();
        page.Reload();
        await Task.Yield();
        Assert.Equal("b", page.SelectedVenue?.Id);
    }

    [Fact]
    public async Task StartAsync_RejectionAndException_ClearBusyAndShowStatus()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<StudyStartResult>.Rejected("insufficient-funds", "You cannot afford this course."));

        await page.SubmitAsync(new StartStudyCommand("a", "b"));

        Assert.False(page.IsBusy);
        Assert.Equal("You cannot afford this course.", page.Status);

        game.SendHandler = (_, _) => throw new InvalidOperationException("transport failed");
        await page.SubmitAsync(new StartStudyCommand("a", "b"));

        Assert.False(page.IsBusy);
        Assert.Equal("transport failed", page.Status);
    }

    [Fact]
    public async Task StartAsync_WhileBusy_DoesNotSubmitSecondCommand()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();
        await page.ActivateAsync();
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.SendHandler = (_, _) => pending.Task;

        var first = page.SubmitAsync(new StartStudyCommand("a", "b"));
        var second = page.SubmitAsync(new StartStudyCommand("a", "b"));
        Assert.True(page.IsBusy);
        Assert.Single(game.SentCommands);

        pending.SetResult(CommandResult<StudyStartResult>.Success(new StudyStartResult("a", "b", ActivityMode.Focused)));
        await first;
        await second;

        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task SharedPresenterStatus_IsMirroredOnPage()
    {
        var (game, session, activity, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("a", "b"),
            new ActivityLabelView("A", "B"),
            ActivityMode.Focused)));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Rejected("x", "Stop rejected."));
        await page.ActivateAsync();
        Assert.True(activity.HasActivity);

        await activity.StopCommand.ExecuteAsync(null);

        Assert.Equal("Stop rejected.", page.Status);
    }

    [Fact]
    public async Task IsRunningOnThisPage_TracksActivityTargetAndClearsOnStop()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();
        await page.ActivateAsync();
        Assert.False(page.IsRunningOnThisPage);

        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("a", "b"),
            new ActivityLabelView("A", "B"))));
        Assert.True(page.IsRunningOnThisPage);

        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Training("a", "b"),
            new ActivityLabelView("A", "B"))));
        Assert.False(page.IsRunningOnThisPage);

        game.Publish(FakeGame.CreateView());
        Assert.False(page.IsRunningOnThisPage);
    }

    [Fact]
    public async Task InactivePage_DoesNotApplyViewsOrEvents()
    {
        var (game, session, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog("a") : throw new NotSupportedException();
        await page.ActivateAsync();
        var views = page.ViewCount;
        page.Deactivate();
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("a", "b"),
            new ActivityLabelView("A", "B"),
            ActivityMode.Focused)));
        game.Emit(new ActivityStarted(new ActivityTarget.Study("a", "b"), ActivityMode.Focused));

        Assert.Equal(views, page.ViewCount);
    }

    private sealed class DisposeAll(IEnumerable<IDisposable> disposables) : IDisposable
    {
        public void Dispose()
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }
}
