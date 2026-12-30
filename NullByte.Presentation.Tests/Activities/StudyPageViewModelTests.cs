using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class StudyPageViewModelTests
{
    private static FacilityQueryResult Facility(
        string id,
        string name,
        FacilityKind kind,
        double experienceMultiplier = 1d,
        decimal costMultiplier = 1m) =>
        new(id, name, kind, experienceMultiplier, costMultiplier);

    private static CourseQueryResult Course(
        string id,
        string name,
        FacilityKind kind,
        decimal costPerSecond,
        params CourseOfferQueryResult[] offers) =>
        new(id, name, kind, costPerSecond, [], offers.ToImmutableArray());

    private static CourseOfferQueryResult Offer(
        string facilityId,
        decimal costPerSecond,
        string skillId,
        double experiencePerSecond) =>
        new(
            facilityId,
            costPerSecond,
            ImmutableDictionary<string, double>.Empty.Add(skillId, experiencePerSecond));

    private static ActivityCatalogQueryResult Catalog() =>
        new(
            [
                Facility("rothman-university", "Rothman University", FacilityKind.University),
                Facility("summit-university", "Summit University", FacilityKind.University, 2d, 3m),
                Facility("iron-gym", "Iron Gym", FacilityKind.Gym)
            ],
            [
                Course(
                    "computer-science",
                    "Computer Science",
                    FacilityKind.University,
                    0m,
                    Offer("rothman-university", 0m, "hacking", 0.5d)),
                Course(
                    "algorithms",
                    "Algorithms",
                    FacilityKind.University,
                    40m,
                    Offer("rothman-university", 40m, "hacking", 2d),
                    Offer("summit-university", 120m, "hacking", 4d)),
                Course(
                    "strength",
                    "Strength",
                    FacilityKind.Gym,
                    30m,
                    Offer("iron-gym", 30m, "strength", 1d))
            ],
            [],
            []);

    private static PlayerView Player(double hackingExperience = 500d) =>
        new(
            1000m,
            "home",
            "home",
            string.Empty,
            14,
            hackingExperience,
            300d,
            600d,
            Skills: [new SkillView("hacking", 14, hackingExperience, 300d, 600d)]);

    private static ActivityView StudyActivity(
        string courseId,
        string facilityId,
        TimeSpan? elapsed = null,
        double hackingXp = 0d,
        ActivityMode mode = ActivityMode.Focused) =>
        TestActivity.View(
            new ActivityTarget.Study(courseId, facilityId),
            new ActivityLabelView(courseId, facilityId),
            mode,
            elapsed ?? TimeSpan.Zero,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("hacking", hackingXp));

    private static ActivityView TrainingActivity() =>
        TestActivity.View(
            new ActivityTarget.Training("strength", "iron-gym"),
            new ActivityLabelView("Strength", "Iron Gym"),
            ActivityMode.Background);

    private static (FakeGame Game, GameSession Session, ActivityPresenter Activity, StudyPageViewModel Page, List<IDisposable> Disposables)
        Create(ActivityView? initialActivity = null, PlayerView? player = null, bool unlocked = true)
    {
        var game = new FakeGame();
        game.QueryHandler = query => query is GetActivityCatalogQuery ? Catalog() : throw new NotSupportedException();
        var unlockedIds = unlocked ? ImmutableArray.Create(UnlockIds.ActivitiesLearn) : ImmutableArray<string>.Empty;
        game.Publish(FakeGame.CreateView(
            player: player ?? Player(),
            unlocked: unlockedIds,
            activity: initialActivity));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new StudyPageViewModel(session, activity, new ImmediateDispatcher());
        return (game, session, activity, page, [page, activity, session]);
    }

    [Fact]
    public async Task ApplyCatalog_MapsUniversitiesCoursesAndTileStates()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["rothman-university", "summit-university"], page.Venues.Select(venue => venue.Id));
        Assert.Equal("1× XP, 1× cost", page.Venues[0].Detail);
        Assert.Equal("2× XP, 3× cost", page.Venues[1].Detail);
        Assert.Equal(["computer-science", "algorithms"], page.Courses.Select(course => course.Id));
        Assert.Equal("Rothman University", page.SelectedVenue?.Name);

        var computerScience = page.Courses[0];
        Assert.Equal("Open stream", computerScience.StateText);
        Assert.Equal("+0.5 Hacking XP/s · Focused", computerScience.RateText);
        Assert.Equal("Free", computerScience.CostText);
        Assert.True(computerScience.CanClick);
        Assert.Equal("Hacking level 14, 67% to level 15", page.HackingProgressText);
        Assert.InRange(page.HackingProgress, 0.66d, 0.67d);
        Assert.Contains("Rothman University", page.StreamText);
        Assert.Contains("Select a course to open a stream", page.StreamText);
        Assert.Equal("Study", page.Title);

        page.SelectVenueCommand.Execute(page.Venues[1]);

        var locked = page.Courses[0];
        Assert.Equal("Rothman University only", locked.StateText);
        Assert.True(locked.IsLocked);
        Assert.False(locked.CanClick);
        var algorithms = page.Courses[1];
        Assert.Equal("Open stream", algorithms.StateText);
        Assert.Equal("+4 Hacking XP/s · Focused", algorithms.RateText);
        Assert.Equal("$120/s", algorithms.CostText);
        Assert.True(algorithms.CanClick);
    }

    [Fact]
    public async Task ToggleCourse_OpenTile_SubmitsStartStudyCommandWithSelectedFacility()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<StudyStartResult>.Success(new StudyStartResult("algorithms", "summit-university", ActivityMode.Focused)));
        await page.ActivateAsync();
        page.SelectVenueCommand.Execute(page.Venues[1]);

        await page.ToggleCourseCommand.ExecuteAsync("algorithms");

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<StartStudyCommand>(sent.Command);
        Assert.Equal("algorithms", command.CourseId);
        Assert.Equal("summit-university", command.FacilityId);
        Assert.Equal(ActivityMode.Focused, command.Mode);
    }

    [Fact]
    public async Task LockedAndBusyTiles_DoNotSubmitCommands()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectVenueCommand.Execute(page.Venues[1]);

        await page.ToggleCourseCommand.ExecuteAsync("computer-science");
        Assert.Empty(game.SentCommands);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: TrainingActivity()));
        await page.ToggleCourseCommand.ExecuteAsync("algorithms");

        Assert.Empty(game.SentCommands);
        Assert.All(page.Courses, course => Assert.Equal("Busy", course.StateText));
        Assert.False(page.Courses[1].CanClick);
        Assert.Contains("Another activity is running", page.StreamText);
        Assert.False(page.IsStreamRunning);
    }

    [Fact]
    public async Task PublishRunningStudyActivity_UpdatesDecryptingTileStreamAndStop()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        await page.ActivateAsync();
        page.SelectVenueCommand.Execute(page.Venues[1]);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: StudyActivity("algorithms", "summit-university", TimeSpan.FromSeconds(60), 240d)));

        Assert.Equal("summit-university", page.SelectedVenue?.Id);
        var running = page.Courses.Single(course => course.Id == "algorithms");
        Assert.Equal("Decrypting", running.StateText);
        Assert.True(running.IsRunning);
        Assert.True(running.CanClick);
        Assert.Equal("Busy", page.Courses.Single(course => course.Id == "computer-science").StateText);
        Assert.Equal("Algorithms stream", page.Title);
        Assert.True(page.IsStreamRunning);
        Assert.Contains("Lecture 7: divide and conquer", page.StreamText);
        Assert.Contains("Select the running course to disconnect", page.StatusText);

        await page.ToggleCourseCommand.ExecuteAsync("algorithms");

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        Assert.IsType<StopActivityCommand>(sent.Command);
    }

    [Fact]
    public async Task RunningRate_UsesViewDeltaEffectiveRate()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectVenueCommand.Execute(page.Venues[1]);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: StudyActivity("algorithms", "summit-university", TimeSpan.Zero, 0d, ActivityMode.Background)));
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: StudyActivity("algorithms", "summit-university", TimeSpan.FromSeconds(5), 10d, ActivityMode.Background)));

        var running = page.Courses.Single(course => course.Id == "algorithms");
        Assert.Equal("+2 Hacking XP/s · Active", running.RateText);
        Assert.Equal("Decrypting", running.StateText);
    }

    [Fact]
    public async Task Activation_WithRunningStudyActivity_SelectsItsVenueAndStream()
    {
        var (_, _, _, page, disposables) = Create(
            initialActivity: StudyActivity("algorithms", "summit-university", TimeSpan.FromSeconds(60), 240d, ActivityMode.Background));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("summit-university", page.SelectedVenue?.Id);
        Assert.Equal("Algorithms stream", page.Title);
        Assert.True(page.IsStreamRunning);
        Assert.Equal("Decrypting", page.Courses.Single(course => course.Id == "algorithms").StateText);
    }

    [Fact]
    public async Task RuntimeReplacement_ClearsStudyState()
    {
        var (_, session, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        var replacement = new FakeGame();
        replacement.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [],
            activity: null));
        session.Replace(replacement);

        Assert.Empty(page.Courses);
        Assert.Empty(page.Venues);
        Assert.Null(page.SelectedVenue);
        Assert.Equal("Study", page.Title);
        Assert.False(page.IsStreamRunning);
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
