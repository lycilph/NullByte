using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.IO;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedStatsViewModelTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static ActivityCatalogView Catalog() => new(
        [
            new FacilityView("rothman-university", "Rothman University", 1d, 1m)
        ],
        [
            new CourseView(
                "algorithms",
                "Algorithms",
                40m,
                [],
                [new CourseOfferView(
                    "rothman-university",
                    40m,
                    System.Collections.Immutable.ImmutableDictionary<string, double>.Empty.Add("hacking", 2d))])
        ],
        [],
        []);

    [Fact]
    public void Views_UpdateMoneyServersHackingAndExposeSharedActivityPresenter()
    {
        var game = new FakeGame();
        game.QueryHandler = query => query switch
        {
            GetActivityCatalogQuery => Catalog(),
            _ => null
        };
        var player = new PlayerView(1234.5m, "n00dles", "home", "scripts", 3, 12.5d, 10d, 20d, 3);
        var activity = TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            ActivityMode.Background,
            TimeSpan.FromSeconds(65),
            moneySpent: 12.5m,
            experienceGained: System.Collections.Immutable.ImmutableDictionary<string, double>
                .Empty.Add("hacking", 3.25d));
        game.Publish(FakeGame.CreateView(player: player, activity: activity));
        var dispatcher = new ImmediateDispatcher();
        using var activityPresenter = new ActivityPresenter(game, dispatcher);
        using var viewModel = new EnhancedStatsViewModel(game, activityPresenter, dispatcher);

        Assert.Equal("$1,234.50", viewModel.MoneyDisplay);
        Assert.Equal(3, viewModel.ServerCount);
        Assert.Equal(3, viewModel.HackingLevel);
        Assert.Equal(12.5d, viewModel.HackingExperience);
        Assert.Equal(0.25d, viewModel.HackingProgress, 6);
        Assert.Equal("Level 3 · 12.5 XP", viewModel.HackingDisplay);
        Assert.Same(activityPresenter, viewModel.Activity);
        Assert.True(viewModel.Activity.HasActivity);
        Assert.True(viewModel.Activity.IsBackground);
        Assert.Equal("Algorithms at Rothman University", viewModel.Activity.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", viewModel.Activity.Details);
        Assert.True(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.True(viewModel.Activity.StopCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(player: player, activity: activity with { Mode = ActivityMode.Focused }));
        Assert.False(viewModel.Activity.IsBackground);
        Assert.False(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.True(viewModel.Activity.StopCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(player: player));
        Assert.False(viewModel.Activity.HasActivity);
        Assert.False(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.False(viewModel.Activity.StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task QuickSave_SavesToDefaultSlotThroughSaveServiceAndReportsStatus()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0 },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromSeconds(1),
                MaxStepsPerIteration = 1,
                MaxBatchSize = 32
            },
            time,
            TaskPoolScheduler.Default);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(
            directory.Path,
            _ => throw new NotSupportedException("Load is not used by quick-save tests."));
        using var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        using var viewModel = new EnhancedStatsViewModel(session, activity, new ImmediateDispatcher(), saves);

        await viewModel.QuickSaveCommand.ExecuteAsync(null);

        Assert.Equal("Quick saved.", viewModel.QuickSaveStatus);
        Assert.True(File.Exists(Path.Combine(directory.Path, "default.json")));
        Assert.False(viewModel.IsQuickSaving);
    }
}
