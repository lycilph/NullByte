using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class ActivityPresenterTests
{
    private static ActivityView CreateActivity(
        ActivityKind kind = ActivityKind.Study,
        ActivityMode mode = ActivityMode.Focused,
        TimeSpan? elapsed = null,
        string courseId = "algorithms",
        string facilityId = "rothman-university",
        string factionId = "test-lab")
    {
        var duration = elapsed ?? TimeSpan.FromSeconds(65);
        return kind == ActivityKind.FactionWork
            ? new ActivityView(
                kind,
                string.Empty,
                string.Empty,
                mode,
                duration,
                0m,
                ImmutableDictionary<string, double>.Empty.Add("hacking", 4.5d),
                factionId,
                FactionWorkKind.Hacking,
                800.25d)
            : new ActivityView(
                kind,
                courseId,
                facilityId,
                mode,
                duration,
                12.5m,
                ImmutableDictionary<string, double>.Empty.Add("hacking", 3.25d));
    }

    private static ActivityCatalogView CreateCatalog(string courseName = "Algorithms") => new(
        [
            new FacilityView("rothman-university", "Rothman University", 1d, 1m),
            new FacilityView("summit-university", "Summit University", 2d, 3m)
        ],
        [
            new CourseView(
                "algorithms",
                courseName,
                40m,
                [],
                [new CourseOfferView(
                    "rothman-university",
                    40m,
                    ImmutableDictionary<string, double>.Empty.Add("hacking", 2d))]),
            new CourseView(
                "computer-science",
                "Computer Science",
                60m,
                [],
                [new CourseOfferView(
                    "rothman-university",
                    60m,
                    ImmutableDictionary<string, double>.Empty.Add("hacking", 3d))])
        ],
        [],
        []);

    private static FactionsView CreateFactions() => new(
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
    ]);

    private static FakeGame CreateGameWithQueries()
    {
        var game = new FakeGame();
        game.QueryHandler = query => query switch
        {
            GetActivityCatalogQuery => CreateCatalog(),
            GetFactionsQuery => CreateFactions(),
            _ => null
        };
        return game;
    }

    private static FakeGame CreateFocusedStudyGame()
    {
        var game = CreateGameWithQueries();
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
        var game = CreateGameWithQueries();
        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityKind.FactionWork)));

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
        game.QueryHandler = query => query switch
        {
            GetActivityCatalogQuery => new ActivityCatalogView(
                [],
                [],
                [
                    new CompanyView(
                        "test-co",
                        "Test Co",
                        "Test company.",
                        12.5d,
                        true,
                        "tester",
                        [
                            new CompanyRankView(
                                "tester",
                                "Tester",
                                10m,
                                5d,
                                ImmutableDictionary<string, double>.Empty,
                                ImmutableDictionary<string, int>.Empty,
                                0d,
                                "No additional requirements",
                                true)
                        ])
                ],
                []),
            _ => null
        };
        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.CompanyWork,
            string.Empty,
            string.Empty,
            ActivityMode.Focused,
            TimeSpan.FromSeconds(65),
            0m,
            ImmutableDictionary<string, double>.Empty.Add("charisma", 4.5d),
            CompanyId: "test-co",
            RankId: "tester",
            MoneyEarned: 12.5m,
            CompanyReputationGained: 8d)));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · COMPANY WORK", presenter.Heading);
        Assert.Equal("Tester at Test Co", presenter.ActivityLabel);
        Assert.Equal(
            "01:05 elapsed · $12.50 earned · 8 reputation · 4.5 Charisma XP",
            presenter.Details);
    }

    [Fact]
    public void Constructor_WithFocusedCrime_ProjectsCrimeHeadingAndLabel()
    {
        var game = new FakeGame();
        game.QueryHandler = query => query switch
        {
            GetActivityCatalogQuery => new ActivityCatalogView(
                [],
                [],
                [],
                [
                    new CrimeView(
                        "mug",
                        "Mug",
                        "Test crime.",
                        TimeSpan.FromSeconds(1),
                        0.6d,
                        150m,
                        ImmutableDictionary<string, double>.Empty.Add("hacking", 6d),
                        ImmutableDictionary<string, double>.Empty.Add("hacking", 1.5d))
                ]),
            _ => null
        };
        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.Crime,
            string.Empty,
            string.Empty,
            ActivityMode.Focused,
            TimeSpan.FromSeconds(65),
            0m,
            ImmutableDictionary<string, double>.Empty.Add("hacking", 3.25d),
            CrimeId: "mug",
            MoneyEarned: 150m)));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · CRIME", presenter.Heading);
        Assert.Equal("Mug", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · $150.00 earned · 3.25 Hacking XP", presenter.Details);
    }

    [Fact]
    public void Constructor_WithBackgroundActivity_ProjectsSummaryAndFocusCommand()
    {
        var game = CreateGameWithQueries();
        game.Publish(FakeGame.CreateView(activity: CreateActivity(mode: ActivityMode.Background)));

        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());

        Assert.True(presenter.HasActivity);
        Assert.False(presenter.IsBlocking);
        Assert.True(presenter.IsBackground);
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

        game.Publish(FakeGame.CreateView(activity: CreateActivity(ActivityKind.FactionWork)));

        Assert.True(presenter.IsBlocking);
        Assert.Equal("FOCUSED · FACTION WORK", presenter.Heading);
        Assert.Equal("Hacking work for Test Lab", presenter.ActivityLabel);
        Assert.Equal("01:05 elapsed · 800.25 reputation · 4.5 Hacking XP", presenter.Details);
        Assert.Equal([false, true], blockingChanges);
    }

    [Fact]
    public void Views_StaleNameLookup_IsIgnoredAfterActivityIdentityChanges()
    {
        var staleCatalog = new TaskCompletionSource<object?>();
        var game = new FakeGame();
        var queries = 0;
        game.AsyncQueryHandler = (query, _) =>
        {
            if (query is not GetActivityCatalogQuery)
                throw new NotSupportedException();
            queries++;
            return queries == 1
                ? staleCatalog.Task
                : Task.FromResult<object?>(CreateCatalog());
        };
        game.Publish(FakeGame.CreateView(activity: CreateActivity()));
        using var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
        Assert.Equal("algorithms at rothman-university", presenter.ActivityLabel);

        game.Publish(FakeGame.CreateView(activity: CreateActivity(
            courseId: "computer-science",
            facilityId: "rothman-university")));
        Assert.Equal("Computer Science at Rothman University", presenter.ActivityLabel);

        staleCatalog.SetResult(CreateCatalog(courseName: "Stale Algorithms"));

        Assert.Equal("Computer Science at Rothman University", presenter.ActivityLabel);
    }

    [Fact]
    public void Dispose_StopsApplyingViewsAndPendingLookups()
    {
        var staleCatalog = new TaskCompletionSource<object?>();
        var game = new FakeGame();
        game.AsyncQueryHandler = (query, _) => query is GetActivityCatalogQuery
            ? staleCatalog.Task
            : throw new NotSupportedException();
        game.Publish(FakeGame.CreateView(activity: CreateActivity()));
        var presenter = new ActivityPresenter(game, new ImmediateDispatcher());
        Assert.True(presenter.IsBlocking);
        Assert.Equal("algorithms at rothman-university", presenter.ActivityLabel);

        presenter.Dispose();
        game.Publish(FakeGame.CreateView(activity: null));
        staleCatalog.SetResult(CreateCatalog(courseName: "Stale Algorithms"));

        Assert.True(presenter.HasActivity);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("algorithms at rothman-university", presenter.ActivityLabel);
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
        var game = CreateGameWithQueries();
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
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);

        var third = CreateGameWithQueries();
        third.Publish(FakeGame.CreateView(activity: CreateActivity()));
        session.Replace(third);
        Assert.True(presenter.IsBlocking);
        Assert.Equal("Algorithms at Rothman University", presenter.ActivityLabel);
    }
}
