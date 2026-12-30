using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;
using NullByte.Presentation.Shared.Activities;

namespace NullByte.Presentation.Tests.Activities;

public sealed class ActivityPresenterTests
{
    private static ActivityView CreateActivity(
        ActivityMode mode = ActivityMode.Focused,
        TimeSpan? elapsed = null) =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            mode,
            elapsed ?? TimeSpan.FromSeconds(65),
            moneySpent: 12.5m,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("hacking", 3.25d));

    private static ActivityView CreateFactionActivity() =>
        TestActivity.View(
            new ActivityTarget.FactionWork("test-lab", FactionWorkKind.Hacking),
            new ActivityLabelView("Test Lab", string.Empty),
            elapsed: TimeSpan.FromSeconds(65),
            factionReputationGained: 800.25d,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("hacking", 4.5d));

    private static FakeGame CreateFocusedStudyGame()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateActivity()));
        return game;
    }

    [Fact]
    public void Constructor_WithFocusedStudyActivity_ProjectsBlockingPanelAndCommands()
    {
        var game = CreateFocusedStudyGame();

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.HasActivity);
        Assert.True(presenter.IsBlocking);
        Assert.False(presenter.IsBackground);
        Assert.False(presenter.IsBusy);
        Assert.Equal(string.Empty, presenter.Status);
        Assert.Equal("FOCUSED · STUDY", presenter.Heading);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", presenter.Details);
        Assert.False(presenter.FocusCommand.CanExecute(null));
        Assert.True(presenter.BackgroundCommand.CanExecute(null));
        Assert.True(presenter.StopCommand.CanExecute(null));
    }

    [Fact]
    public void Constructor_WithFocusedFactionWork_ProjectsFactionHeadingLabelAndDetails()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateFactionActivity()));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.HasActivity);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · FACTION WORK", presenter.Heading);
        Assert.Equal("Hacking work for Test Lab", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · 800.25 reputation · 4.5 Hacking XP", presenter.Details);
    }

    [Fact]
    public void Constructor_WithFocusedCompanyWork_ProjectsCompanyHeadingAndLabel()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.CompanyWork("test-co", "software", "tester"),
            new ActivityLabelView("Test Co", "Software, Tester"),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(65),
            moneyEarned: 12.5m,
            companyReputationGained: 8d,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("charisma", 4.5d))));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · COMPANY WORK", presenter.Heading);
        Assert.Equal("Software, Tester at Test Co", presenter.ActivityLabel);
        Assert.Equal(
            "01:05 elapsed · $12.50 earned · 8 reputation · 4.5 Charisma XP",
            presenter.Details);
    }

    [Fact]
    public void Constructor_WithFocusedCrime_ProjectsCrimeHeadingAndLabel()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Crime("mug"),
            new ActivityLabelView("Mug", string.Empty),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(65),
            moneyEarned: 150m,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("hacking", 3.25d))));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · CRIME", presenter.Heading);
        Assert.Equal("Mug", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · $150.00 earned · 3.25 Hacking XP", presenter.Details);
    }

    [Fact]
    public void Constructor_WithBackgroundActivity_ProjectsSummaryAndFocusCommand()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.HasActivity);
        Assert.False(presenter.IsBlocking);
        Assert.True(presenter.IsBackground);
        Assert.Equal("BACKGROUND · STUDY", presenter.Heading);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", presenter.Details);
        Assert.True(presenter.FocusCommand.CanExecute(null));
        Assert.False(presenter.BackgroundCommand.CanExecute(null));
        Assert.True(presenter.StopCommand.CanExecute(null));
    }

    [Fact]
    public void Views_ModeAndActivityChanges_UpdateProjectionBlockingAndCommands()
    {
        var game = CreateFocusedStudyGame();
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
        var blockingChanges = new List<bool>();
        presenter.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ActivityPresenter.IsBlocking))
                blockingChanges.Add(presenter.IsBlocking);
        };

        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));

        Assert.False(presenter.IsBlocking);
        Assert.True(presenter.IsBackground);
        Assert.Equal("BACKGROUND · STUDY", presenter.Heading);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", presenter.Details);
        Assert.True(presenter.FocusCommand.CanExecute(null));
        Assert.False(presenter.BackgroundCommand.CanExecute(null));
        Assert.True(presenter.StopCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(activity: null));

        Assert.False(presenter.HasActivity);
        Assert.False(presenter.IsBlocking);
        Assert.False(presenter.IsBackground);
        Assert.Equal("FOCUSED · STUDY", presenter.Heading);
        Assert.Equal(string.Empty, presenter.ActivityLabel);
        Assert.Equal(string.Empty, presenter.Details);
        Assert.Equal(string.Empty, presenter.Status);
        Assert.False(presenter.FocusCommand.CanExecute(null));
        Assert.False(presenter.BackgroundCommand.CanExecute(null));
        Assert.False(presenter.StopCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(activity: CreateFactionActivity()));

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · FACTION WORK", presenter.Heading);
        Assert.Equal("Hacking work for Test Lab", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · 800.25 reputation · 4.5 Hacking XP", presenter.Details);
        Assert.Equal([false, true], blockingChanges);
    }

    [Fact]
    public void Views_PublishedLabels_UpdateActivityLabelWithoutQueryingCatalogs()
    {
        var game = new FakeGame
        {
            QueryHandler = _ => throw new InvalidOperationException("ActivityPresenter must not query catalogs."),
            AsyncQueryHandler = (_, _) => throw new InvalidOperationException("ActivityPresenter must not query catalogs.")
        };
        game.Publish(FakeGame.CreateView(activity: CreateActivity()));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);

        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Summit University"),
            elapsed: TimeSpan.FromSeconds(65))));
        Assert.Equal("Algorithms at Summit University", presenter.ActivityLabel);

        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("computer-science", "rothman-university"),
            new ActivityLabelView("Computer Science", "Rothman University"))));
        Assert.Equal("Computer Science at Rothman University", presenter.ActivityLabel);
    }

    [Fact]
    public async Task Views_SameTargetUpdate_PreservesRejectionStatusUntilTargetChanges()
    {
        var game = CreateFocusedStudyGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<bool>.Rejected("rejected", "The activity command was rejected."));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        await presenter.BackgroundCommand.ExecuteAsync(null);
        Assert.Equal("The activity command was rejected.", presenter.Status);

        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));
        Assert.Equal("The activity command was rejected.", presenter.Status);

        game.Publish(FakeGame.CreateView(activity: CreateFactionActivity()));
        Assert.Equal(string.Empty, presenter.Status);
    }

    [Fact]
    public void Dispose_StopsApplyingViews()
    {
        var game = CreateFocusedStudyGame();
        var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
        Assert.True(presenter.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);

        presenter.Dispose();
        game.Publish(FakeGame.CreateView(activity: null));

        Assert.True(presenter.HasActivity);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);
    }

    [Fact]
    public async Task Commands_SubmitTypedCommandsAsUiActor()
    {
        var game = CreateFocusedStudyGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        await presenter.BackgroundCommand.ExecuteAsync(null);
        await presenter.StopCommand.ExecuteAsync(null);

        Assert.Equal(2, game.SentCommands.Count);
        Assert.Equal(Actor.Ui, game.SentCommands[0].Actor);
        var background = Assert.IsType<SetActivityModeCommand>(game.SentCommands[0].Command);
        Assert.Equal(ActivityMode.Background, background.Mode);
        Assert.Equal(Actor.Ui, game.SentCommands[1].Actor);
        Assert.IsType<StopActivityCommand>(game.SentCommands[1].Command);
    }

    [Fact]
    public async Task FocusCommand_WithBackgroundActivity_SubmitsFocusedModeAsUiActor()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        await presenter.FocusCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var focus = Assert.IsType<SetActivityModeCommand>(sent.Command);
        Assert.Equal(ActivityMode.Focused, focus.Mode);
    }

    [Fact]
    public async Task Commands_WhileInFlight_DisableActionsShowRejectionThenRecover()
    {
        var game = CreateFocusedStudyGame();
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.SendHandler = (_, _) => pending.Task;
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        var command = presenter.BackgroundCommand.ExecuteAsync(null);
        Assert.True(presenter.IsBusy);
        Assert.False(presenter.FocusCommand.CanExecute(null));
        Assert.False(presenter.BackgroundCommand.CanExecute(null));
        Assert.False(presenter.StopCommand.CanExecute(null));

        pending.SetResult(CommandResult<bool>.Rejected("no-active-activity", "No activity is active."));
        await command;

        Assert.False(presenter.IsBusy);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("No activity is active.", presenter.Status);
        Assert.False(presenter.FocusCommand.CanExecute(null));
        Assert.True(presenter.BackgroundCommand.CanExecute(null));
        Assert.True(presenter.StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task Commands_WhenRejectedWithoutMessage_UseActionFallbackStatus()
    {
        var game = CreateFocusedStudyGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Rejected("x", null!));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        await presenter.BackgroundCommand.ExecuteAsync(null);
        Assert.Equal("Unable to switch to background mode.", presenter.Status);

        await presenter.StopCommand.ExecuteAsync(null);
        Assert.Equal("Unable to stop the activity.", presenter.Status);

        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));
        await presenter.FocusCommand.ExecuteAsync(null);
        Assert.Equal("Unable to focus the activity.", presenter.Status);
    }

    [Fact]
    public void SessionReplacement_NewGameView_UpdatesProjectionAndNames()
    {
        var first = CreateFocusedStudyGame();
        using var session = new GameSession(first);
        using var presenter = new ActivityPresenter(session, new ImmediateDispatcher());
        Assert.True(presenter.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);

        var second = new FakeGame();
        second.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));
        session.Replace(second);
        Assert.False(presenter.IsBlocking);
        Assert.True(presenter.IsBackground);
        Assert.Equal("BACKGROUND · STUDY", presenter.Heading);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);

        var third = new FakeGame();
        third.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("computer-science", "summit-university"),
            new ActivityLabelView("Computer Science", "Summit University"))));
        session.Replace(third);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("Computer Science at Summit University", presenter.ActivityLabel);
    }
}
