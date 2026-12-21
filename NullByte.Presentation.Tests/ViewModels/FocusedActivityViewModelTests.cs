using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class FocusedActivityViewModelTests
{
    private static ActivityView CreateActivity(
        ActivityMode mode = ActivityMode.Focused,
        TimeSpan? elapsed = null) =>
        new(
            ActivityKind.Study,
            "algorithms",
            "rothman-university",
            mode,
            elapsed ?? TimeSpan.FromSeconds(65),
            12.5m,
            3.25d);

    private static StudyCatalogView CreateCatalog() => new(
        [
            new StudyFacilityView("rothman-university", "Rothman University", 1d, 1m),
            new StudyFacilityView("summit-university", "Summit University", 2d, 3m)
        ],
        [
            new StudyCourseView(
                "algorithms",
                "Algorithms",
                40m,
                [],
                [new StudyOfferView("rothman-university", 40m, 2d)])
        ]);

    private static FakeGame CreateFocusedGame()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateActivity()));
        game.QueryHandler = query => query is GetStudyCatalogQuery ? CreateCatalog() : null;
        return game;
    }

    [Fact]
    public void Constructor_WithFocusedCurrentActivity_StartsBlockingWithCatalogNamesAndDetails()
    {
        var game = CreateFocusedGame();

        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());

        Assert.True(viewModel.IsBlocking);
        Assert.False(viewModel.IsBusy);
        Assert.Equal("FOCUSED · STUDY", viewModel.Heading);
        Assert.Equal("Algorithms", viewModel.CourseName);
        Assert.Equal("Rothman University", viewModel.FacilityName);
        Assert.Equal("Algorithms at Rothman University", viewModel.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", viewModel.Details);
        Assert.True(viewModel.BackgroundCommand.CanExecute(null));
        Assert.True(viewModel.StopCommand.CanExecute(null));
    }

    [Fact]
    public void Constructor_WithFocusedFactionWork_StartsBlockingWithFactionNameAndDetails()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.FactionWork,
            string.Empty,
            string.Empty,
            ActivityMode.Focused,
            TimeSpan.FromSeconds(65),
            0m,
            4.5d,
            "test-lab",
            FactionWorkKind.Hacking,
            800.25d)));
        game.QueryHandler = query => query is GetFactionsQuery
            ? new FactionsView(
            [
                new FactionStandingView(
                    "test-lab",
                    "Test Lab",
                    "Test lab.",
                    false,
                    true,
                    800.25d,
                    0d,
                    false,
                    "No additional requirements",
                    [FactionWorkKind.Hacking],
                    [])
            ])
            : null;

        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());

        Assert.True(viewModel.IsBlocking);
        Assert.Equal("FOCUSED · FACTION WORK", viewModel.Heading);
        Assert.Equal("Test Lab", viewModel.CourseName);
        Assert.Equal(string.Empty, viewModel.FacilityName);
        Assert.Equal("Hacking work for Test Lab", viewModel.ActivityLabel);
        Assert.Equal("01:05 elapsed · 800.25 reputation · 4.5 Hacking XP", viewModel.Details);
    }

    [Fact]
    public void Views_ModeAndActivityChanges_UpdateBlockingAndClearPanel()
    {
        var game = CreateFocusedGame();
        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());
        var blockingChanges = new List<bool>();
        viewModel.BlockingChanged += blockingChanges.Add;

        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Background)));
        Assert.False(viewModel.IsBlocking);
        Assert.Equal(string.Empty, viewModel.ActivityLabel);
        Assert.Equal(string.Empty, viewModel.Details);
        Assert.False(viewModel.BackgroundCommand.CanExecute(null));
        Assert.False(viewModel.StopCommand.CanExecute(null));
        Assert.Equal([false], blockingChanges);

        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Focused)));
        Assert.True(viewModel.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", viewModel.ActivityLabel);
        Assert.Equal([false, true], blockingChanges);

        game.Publish(FakeGame.CreateView(activity: null));
        Assert.False(viewModel.IsBlocking);
        Assert.Equal(string.Empty, viewModel.Status);
        Assert.Equal([false, true, false], blockingChanges);
    }

    [Fact]
    public async Task Commands_SubmitTypedCommandsAsUiActor()
    {
        var game = CreateFocusedGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());

        await viewModel.BackgroundCommand.ExecuteAsync(null);
        await viewModel.StopCommand.ExecuteAsync(null);

        Assert.Equal(2, game.SentCommands.Count);
        Assert.Equal(Actor.Ui, game.SentCommands[0].Actor);
        var background = Assert.IsType<SetActivityModeCommand>(game.SentCommands[0].Command);
        Assert.Equal(ActivityMode.Background, background.Mode);
        Assert.Equal(Actor.Ui, game.SentCommands[1].Actor);
        Assert.IsType<StopActivityCommand>(game.SentCommands[1].Command);
    }

    [Fact]
    public async Task Commands_WhileInFlight_DisableActionsAndShowRejectionThenRecover()
    {
        var game = CreateFocusedGame();
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.SendHandler = (_, _) => pending.Task;
        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());

        var command = viewModel.BackgroundCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.BackgroundCommand.CanExecute(null));
        Assert.False(viewModel.StopCommand.CanExecute(null));

        pending.SetResult(CommandResult<bool>.Rejected("no-active-activity", "No activity is active."));
        await command;

        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.IsBlocking);
        Assert.Equal("No activity is active.", viewModel.Status);
        Assert.True(viewModel.BackgroundCommand.CanExecute(null));
        Assert.True(viewModel.StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task Commands_WhenRejectedWithNoMessage_UseFallbackStatus()
    {
        var game = CreateFocusedGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Rejected("x", null!));
        using var viewModel = new FocusedActivityViewModel(game, new ImmediateDispatcher());

        await viewModel.BackgroundCommand.ExecuteAsync(null);

        Assert.Equal("Unable to switch to background mode.", viewModel.Status);
        await viewModel.StopCommand.ExecuteAsync(null);
        Assert.Equal("Unable to stop the activity.", viewModel.Status);
    }

    [Fact]
    public void SessionReplacement_NewGameView_UpdatesBlockingAndNames()
    {
        var first = CreateFocusedGame();
        using var session = new GameSession(first);
        using var viewModel = new FocusedActivityViewModel(session, new ImmediateDispatcher());
        Assert.True(viewModel.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", viewModel.ActivityLabel);

        var second = new FakeGame();
        second.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Background)));
        session.Replace(second);
        Assert.False(viewModel.IsBlocking);
        Assert.Equal(string.Empty, viewModel.ActivityLabel);

        var third = new FakeGame();
        third.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityMode.Focused)));
        third.QueryHandler = query => query is GetStudyCatalogQuery ? CreateCatalog() : null;
        session.Replace(third);

        Assert.True(viewModel.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", viewModel.ActivityLabel);
    }
}
