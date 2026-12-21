using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.IO;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedStatsViewModelTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static StudyCatalogView Catalog() => new(
        [
            new StudyFacilityView("rothman-university", "Rothman University", 1d, 1m)
        ],
        [
            new StudyCourseView(
                "algorithms",
                "Algorithms",
                40m,
                [],
                [new StudyOfferView("rothman-university", 40m, 2d)])
        ]);

    [Fact]
    public void Views_UpdateMoneyServersHackingAndActivitySummary()
    {
        var game = new FakeGame();
        game.QueryHandler = query => query switch
        {
            GetStudyCatalogQuery => Catalog(),
            _ => null
        };
        var player = new PlayerView(1234.5m, "n00dles", "home", "scripts", 3, 12.5d, 10d, 20d, 3);
        var activity = new ActivityView(
            ActivityKind.Study,
            "algorithms",
            "rothman-university",
            ActivityMode.Background,
            TimeSpan.FromSeconds(65),
            12.5m,
            3.25d);
        game.Publish(FakeGame.CreateView(player: player, activity: activity));

        using var viewModel = new EnhancedStatsViewModel(game, new ImmediateDispatcher());

        Assert.Equal("$1,234.50", viewModel.MoneyDisplay);
        Assert.Equal(3, viewModel.ServerCount);
        Assert.Equal(3, viewModel.HackingLevel);
        Assert.Equal(12.5d, viewModel.HackingExperience);
        Assert.Equal(0.25d, viewModel.HackingProgress, 6);
        Assert.Equal("Level 3 · 12.5 XP", viewModel.HackingDisplay);
        Assert.True(viewModel.HasActivity);
        Assert.True(viewModel.IsBackgroundActivity);
        Assert.Equal("Algorithms at Rothman University", viewModel.ActivityName);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", viewModel.ActivityDetails);
        Assert.True(viewModel.FocusActivityCommand.CanExecute(null));
        Assert.True(viewModel.StopActivityCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(player: player, activity: activity with { Mode = ActivityMode.Focused }));
        Assert.False(viewModel.IsBackgroundActivity);
        Assert.False(viewModel.FocusActivityCommand.CanExecute(null));
        Assert.True(viewModel.StopActivityCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(player: player));
        Assert.False(viewModel.HasActivity);
        Assert.False(viewModel.FocusActivityCommand.CanExecute(null));
        Assert.False(viewModel.StopActivityCommand.CanExecute(null));
    }

    [Fact]
    public async Task ActivityCommands_SubmitAsUiActor_disabledInFlightAndReportRejection()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.FactionWork,
            string.Empty,
            string.Empty,
            ActivityMode.Background,
            TimeSpan.Zero,
            0m,
            0d,
            "test-lab",
            FactionWorkKind.Hacking,
            0d)));
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.SendHandler = (_, _) => pending.Task;
        using var viewModel = new EnhancedStatsViewModel(game, new ImmediateDispatcher());

        var focus = viewModel.FocusActivityCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsActivityBusy);
        Assert.False(viewModel.FocusActivityCommand.CanExecute(null));
        Assert.False(viewModel.StopActivityCommand.CanExecute(null));
        pending.SetResult(CommandResult<bool>.Rejected("activity-already-running", "Busy."));
        await focus;

        Assert.False(viewModel.IsActivityBusy);
        Assert.Equal("Busy.", viewModel.ActivityStatus);
        Assert.Equal(Actor.Ui, Assert.Single(game.SentCommands).Actor);
        var focusCommand = Assert.IsType<SetActivityModeCommand>(game.SentCommands[0].Command);
        Assert.Equal(ActivityMode.Focused, focusCommand.Mode);

        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        await viewModel.StopActivityCommand.ExecuteAsync(null);
        Assert.Equal(2, game.SentCommands.Count);
        Assert.Equal(Actor.Ui, game.SentCommands[1].Actor);
        Assert.IsType<StopActivityCommand>(game.SentCommands[1].Command);
    }

    [Fact]
    public async Task QuickSave_SavesToDefaultSlotThroughSaveServiceAndReportsStatus()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            GameSetup.Starter with { RandomSeed = 0 },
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
        using var viewModel = new EnhancedStatsViewModel(session, new ImmediateDispatcher(), saves);

        await viewModel.QuickSaveCommand.ExecuteAsync(null);

        Assert.Equal("Quick saved.", viewModel.QuickSaveStatus);
        Assert.True(File.Exists(Path.Combine(directory.Path, "default.json")));
        Assert.False(viewModel.IsQuickSaving);
    }
}
