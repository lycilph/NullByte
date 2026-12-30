using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Content;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class TrainingPageViewModelTests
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

    private static CourseOfferQueryResult Offer(
        string facilityId,
        decimal costPerSecond,
        params (string SkillId, double Rate)[] rates)
    {
        var builder = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var (skillId, rate) in rates)
            builder[skillId] = rate;
        return new CourseOfferQueryResult(facilityId, costPerSecond, builder.ToImmutable());
    }

    private static ActivityCatalogQueryResult Catalog(
        bool agilityAtIron = false,
        bool includeValidCourses = true)
    {
        var facilities = new[]
        {
            Facility("iron-gym", "Iron Gym", FacilityKind.Gym),
            Facility("powerhouse-gym", "Powerhouse Gym", FacilityKind.Gym, 2d, 4m),
            Facility("rothman-university", "Rothman University", FacilityKind.University)
        };

        var courses = new List<CourseQueryResult>
        {
            Course("combo", "Combo", FacilityKind.Gym, 10m, Offer("iron-gym", 10m, ("strength", 1d), ("defense", 1d))),
            Course("zero", "Zero", FacilityKind.Gym, 10m, Offer("iron-gym", 10m, "strength", 0d)),
            Course(
                "algorithms",
                "Algorithms",
                FacilityKind.University,
                40m,
                Offer("rothman-university", 40m, "hacking", 2d))
        };

        if (includeValidCourses)
        {
            courses.Add(Course(
                "strength",
                "Strength",
                FacilityKind.Gym,
                30m,
                Offer("iron-gym", 30m, "strength", 1d),
                Offer("powerhouse-gym", 120m, "strength", 2d)));
            courses.Add(Course(
                "defense",
                "Defense",
                FacilityKind.Gym,
                30m,
                Offer("iron-gym", 30m, "defense", 1d),
                Offer("powerhouse-gym", 120m, "defense", 2d)));
            courses.Add(Course(
                "dexterity",
                "Dexterity",
                FacilityKind.Gym,
                20m,
                Offer("iron-gym", 20m, "dexterity", 0.5d),
                Offer("powerhouse-gym", 80m, "dexterity", 1d)));
            var agilityOffers = agilityAtIron
                ? new[]
                {
                    Offer("iron-gym", 40m, "agility", 1d),
                    Offer("powerhouse-gym", 160m, "agility", 2d)
                }
                : [Offer("powerhouse-gym", 160m, "agility", 2d)];
            courses.Add(Course("agility", "Agility", FacilityKind.Gym, 40m, agilityOffers));
        }

        return new ActivityCatalogQueryResult(facilities.ToImmutableArray(), courses.ToImmutableArray(), [], []);
    }

    private static PlayerView Player(params SkillView[] skills) =>
        new(
            1000m,
            "home",
            "home",
            string.Empty,
            1,
            0d,
            0d,
            0d,
            0,
            Skills: skills.ToImmutableArray());

    private static PlayerView DefaultPlayer() =>
        Player(
            new SkillView(SkillIds.Strength, 12, 150d, 100d, 200d),
            new SkillView(SkillIds.Defense, 9, 120d, 100d, 200d),
            new SkillView(SkillIds.Dexterity, 15, 30d, 0d, 60d),
            new SkillView(SkillIds.Agility, 11, 10d, 0d, 40d));

    private static ActivityView TrainingActivity(
        string courseId,
        string facilityId,
        string skillId,
        double experience,
        TimeSpan? elapsed = null,
        ActivityMode mode = ActivityMode.Focused) =>
        TestActivity.View(
            new ActivityTarget.Training(courseId, facilityId),
            new ActivityLabelView(courseId, facilityId),
            mode,
            elapsed ?? TimeSpan.Zero,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add(skillId, experience));

    private static ActivityView StudyActivity() =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused);

    private static (FakeGame Game, GameSession Session, ActivityPresenter Activity, TrainingPageViewModel Page, List<IDisposable> Disposables)
        Create(
            ActivityView? initialActivity = null,
            PlayerView? player = null,
            bool agilityAtIron = false,
            bool includeValidCourses = true,
            Func<ActivityCatalogQueryResult>? catalog = null)
    {
        var game = new FakeGame();
        var resolvedCatalog = catalog ?? (() => Catalog(agilityAtIron, includeValidCourses));
        game.QueryHandler = query => query is GetActivityCatalogQuery
            ? resolvedCatalog()
            : throw new NotSupportedException();
        game.Publish(FakeGame.CreateView(
            player: player ?? DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: initialActivity));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new TrainingPageViewModel(session, activity, new ImmediateDispatcher());
        return (game, session, activity, page, [page, activity, session]);
    }

    private static TrainingSkillViewModel Skill(TrainingPageViewModel page, string skillId) =>
        page.Skills.Single(skill => skill.SkillId == skillId);

    [Fact]
    public async Task ApplyCatalog_MapsGymsSkillsLevelsFocusedRatesAndUnavailableState()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["iron-gym", "powerhouse-gym"], page.Venues.Select(venue => venue.Id));
        Assert.Equal("1× XP, 1× cost", page.Venues[0].Detail);
        Assert.Equal("2× XP, 4× cost", page.Venues[1].Detail);
        Assert.Equal(["strength", "defense", "dexterity", "agility"], page.Skills.Select(skill => skill.SkillId));
        Assert.Equal("iron-gym", page.SelectedVenue?.Id);
        Assert.Equal("strength", page.SelectedSkill?.SkillId);
        Assert.Same(Skill(page, "strength"), page.BodyScan.Arms);
        Assert.Same(Skill(page, "defense"), page.BodyScan.Torso);
        Assert.Same(Skill(page, "dexterity"), page.BodyScan.Hands);
        Assert.Same(Skill(page, "agility"), page.BodyScan.Legs);

        var strength = Skill(page, "strength");
        Assert.Equal("Strength, level 12", strength.LevelText);
        Assert.Equal(0.5d, strength.Progress, 6);
        Assert.Equal("Arms · next in 00:50", strength.SummaryText);
        Assert.Equal("+1 Strength XP/s · Focused", strength.RateText);
        Assert.Equal("Arms, strength level 12", strength.AutomationName);
        Assert.True(strength.IsSelected);
        Assert.False(strength.IsTraining);
        Assert.False(strength.IsUnavailable);

        var defense = Skill(page, "defense");
        Assert.Equal("Torso · next in 01:20", defense.SummaryText);
        Assert.Equal("+1 Defense XP/s · Focused", defense.RateText);

        var agility = Skill(page, "agility");
        Assert.True(agility.IsUnavailable);
        Assert.Equal("Legs · Not offered at Iron Gym", agility.SummaryText);
        Assert.Equal("Agility rate unavailable", agility.RateText);
        Assert.Contains("not offered at Iron Gym", agility.AutomationName);

        Assert.Equal("Start strength training", page.ActionLabel);
        Assert.True(page.ToggleTrainingCommand.CanExecute(null));
        Assert.Contains("Arms ready: +1 Strength XP/s · Focused at Iron Gym, $30/s", page.StatusText);
    }

    [Fact]
    public async Task SelectedVenueChange_UpdatesFocusedRatesAndAvailability()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectVenueCommand.Execute(page.Venues[1]);

        var strength = Skill(page, "strength");
        Assert.Equal("Arms · next in 00:25", strength.SummaryText);
        Assert.Equal("+2 Strength XP/s · Focused", strength.RateText);
        var agility = Skill(page, "agility");
        Assert.False(agility.IsUnavailable);
        Assert.Equal("Legs · next in 00:15", agility.SummaryText);
        Assert.Equal("+2 Agility XP/s · Focused", agility.RateText);
        Assert.Contains("Arms ready: +2 Strength XP/s · Focused at Powerhouse Gym, $120/s", page.StatusText);
    }

    [Fact]
    public async Task UnavailableSkill_SelectsShowsReasonAndCannotStart()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectSkillCommand.Execute("agility");

        Assert.Equal("agility", page.SelectedSkill?.SkillId);
        Assert.True(Skill(page, "agility").IsUnavailable);
        Assert.Equal("Legs · Not offered at Iron Gym", Skill(page, "agility").SummaryText);
        Assert.Equal("Start agility training", page.ActionLabel);
        Assert.False(page.ToggleTrainingCommand.CanExecute(null));
        Assert.Contains("Agility is not offered at Iron Gym.", page.StatusText);

        await page.ToggleTrainingCommand.ExecuteAsync(null);
        Assert.Empty(game.SentCommands);

        page.SelectVenueCommand.Execute(page.Venues[1]);
        Assert.False(Skill(page, "agility").IsUnavailable);
        Assert.True(page.ToggleTrainingCommand.CanExecute(null));
    }

    [Fact]
    public async Task InvalidTrainingCourses_AreExcludedFromMapping()
    {
        var (game, _, _, page, disposables) = Create(includeValidCourses: false);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Assert.All(page.Skills, skill =>
        {
            Assert.True(skill.IsUnavailable);
            Assert.False(page.ToggleTrainingCommand.CanExecute(null));
        });
        Assert.Equal("Arms · Not offered at Iron Gym", Skill(page, "strength").SummaryText);

        await page.ToggleTrainingCommand.ExecuteAsync(null);
        Assert.Empty(game.SentCommands);
    }

    [Fact]
    public async Task StartTraining_SubmitsFocusedCommandForFirstValidMappedCourseAndSelectedGym()
    {
        var (game, _, _, page, disposables) = Create(agilityAtIron: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectVenueCommand.Execute(page.Venues[1]);
        page.SelectSkillCommand.Execute("defense");
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<TrainingStartResult>.Success(
                new TrainingStartResult("defense", "powerhouse-gym", ActivityMode.Focused)));

        await page.ToggleTrainingCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<StartTrainingCommand>(sent.Command);
        Assert.Equal("defense", command.CourseId);
        Assert.Equal("powerhouse-gym", command.FacilityId);
        Assert.Equal(ActivityMode.Focused, command.Mode);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task StartTraining_InsufficientFundsRejection_ShowsCoreMessageAndClearsBusy()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<TrainingStartResult>.Rejected("insufficient-funds", "You cannot afford this course."));

        await page.ToggleTrainingCommand.ExecuteAsync(null);

        Assert.False(page.IsBusy);
        Assert.Equal("You cannot afford this course.", page.StatusText);
    }

    [Fact]
    public async Task RunningTraining_ShowsRegionEffectiveRateEtaStatusAndStops()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        await page.ActivateAsync();

        game.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: TrainingActivity("strength", "iron-gym", "strength", 0d, TimeSpan.Zero)));
        game.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: TrainingActivity("strength", "iron-gym", "strength", 10d, TimeSpan.FromSeconds(5))));

        var strength = Skill(page, "strength");
        Assert.True(strength.IsTraining);
        Assert.True(strength.IsSelected);
        Assert.Equal("+2 Strength XP/s · Active", strength.RateText);
        Assert.Equal("Arms · next in 00:25", strength.SummaryText);
        Assert.Equal("Arms, strength level 12, training", strength.AutomationName);
        Assert.False(Skill(page, "defense").IsTraining);
        Assert.Equal("Stop strength training", page.ActionLabel);
        Assert.True(page.IsSelectedSkillRunning);
        Assert.True(page.ToggleTrainingCommand.CanExecute(null));
        Assert.Equal("Arms under load: +2 strength/s at Iron Gym, $30/s", page.StatusText);
        Assert.True(page.IsRunningOnThisPage);

        await page.ToggleTrainingCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        Assert.IsType<StopActivityCommand>(sent.Command);

        game.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: null));

        Assert.False(strength.IsTraining);
        Assert.Equal("+1 Strength XP/s · Focused", strength.RateText);
        Assert.Equal("Start strength training", page.ActionLabel);
        Assert.False(page.IsSelectedSkillRunning);
        Assert.Contains("Arms ready: +1 Strength XP/s · Focused at Iron Gym", page.StatusText);
    }

    [Fact]
    public async Task RunningRate_TracksModeSwitchAndPauseAcrossViews()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        PublishActivity(TrainingActivity("strength", "iron-gym", "strength", 0d, TimeSpan.Zero, ActivityMode.Focused));
        PublishActivity(TrainingActivity("strength", "iron-gym", "strength", 4d, TimeSpan.FromSeconds(2), ActivityMode.Focused));
        Assert.Equal("+2 Strength XP/s · Active", Skill(page, "strength").RateText);
        Assert.Equal("Arms · next in 00:25", Skill(page, "strength").SummaryText);

        PublishActivity(TrainingActivity("strength", "iron-gym", "strength", 4.5d, TimeSpan.FromSeconds(3), ActivityMode.Background));
        Assert.Equal("+0.5 Strength XP/s · Active", Skill(page, "strength").RateText);
        Assert.Equal("Arms · next in 01:40", Skill(page, "strength").SummaryText);

        PublishActivity(TrainingActivity("strength", "iron-gym", "strength", 4.5d, TimeSpan.FromSeconds(3), ActivityMode.Background));
        Assert.Equal("+0.5 Strength XP/s · Active", Skill(page, "strength").RateText);
        Assert.Equal("Arms · next in 01:40", Skill(page, "strength").SummaryText);

        void PublishActivity(ActivityView activity)
        {
            game.Publish(FakeGame.CreateView(
                player: DefaultPlayer(),
                unlocked: [UnlockIds.ActivitiesLearn],
                activity: activity));
        }
    }

    [Fact]
    public async Task Progress_UsesBothEndsAndMissingSkillShowsNoEtaOrRate()
    {
        var (game, _, _, page, disposables) = Create(player: Player(
            new SkillView(SkillIds.Strength, 12, 100d, 100d, 200d)));
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        var strength = Skill(page, "strength");
        Assert.Equal(0d, strength.Progress, 6);
        Assert.Equal("Arms · next in 01:40", strength.SummaryText);
        Assert.Equal("0% to level 13", strength.ProgressText);

        game.Publish(FakeGame.CreateView(
            player: Player(new SkillView(SkillIds.Strength, 12, 200d, 100d, 200d)),
            unlocked: [UnlockIds.ActivitiesLearn]));

        Assert.Equal(1d, strength.Progress, 6);
        Assert.Equal("100% to level 13", strength.ProgressText);
        Assert.Equal("Arms · next in 00:00", strength.SummaryText);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn]));

        Assert.Equal(0d, strength.Progress, 6);
        Assert.Equal("Arms · next in —", strength.SummaryText);
        Assert.Equal("+1 Strength XP/s · Focused", strength.RateText);
    }

    [Fact]
    public async Task PendingSkillSelection_IsAppliedWhenCatalogLoads()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);

        page.SelectSkillOnActivation("defense");
        await page.ActivateAsync();

        Assert.Equal("defense", page.SelectedSkill?.SkillId);
        Assert.True(Skill(page, "defense").IsSelected);
        Assert.False(Skill(page, "strength").IsSelected);
        Assert.Equal("Start defense training", page.ActionLabel);
    }

    [Fact]
    public async Task Activation_WithRunningTrainingActivity_SelectsItsVenueAndSkill()
    {
        var (game, _, _, page, disposables) = Create(
            initialActivity: TrainingActivity("defense", "powerhouse-gym", "defense", 12d, TimeSpan.FromSeconds(6), ActivityMode.Background));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("powerhouse-gym", page.SelectedVenue?.Id);
        Assert.Equal("defense", page.SelectedSkill?.SkillId);
        var defense = Skill(page, "defense");
        Assert.True(defense.IsTraining);
        Assert.Equal("+2 Defense XP/s · Focused", defense.RateText);
        Assert.Equal("Stop defense training", page.ActionLabel);
        Assert.Contains("Torso under load: +2 defense/s at Powerhouse Gym, $120/s", page.StatusText);

        game.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: TrainingActivity("defense", "powerhouse-gym", "defense", 16d, TimeSpan.FromSeconds(8), ActivityMode.Background)));

        Assert.Equal("+2 Defense XP/s · Active", defense.RateText);
    }

    [Fact]
    public async Task OtherActivityRunning_DisablesStartAndNamesRunningActivity()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectSkillCommand.Execute("defense");

        game.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: StudyActivity()));

        Assert.All(page.Skills, skill => Assert.False(skill.IsTraining));
        Assert.Equal("Start defense training", page.ActionLabel);
        Assert.False(page.ToggleTrainingCommand.CanExecute(null));
        Assert.Contains("Another activity is running: Algorithms at Rothman University.", page.StatusText);
        Assert.Equal("+1 Defense XP/s · Focused", Skill(page, "defense").RateText);

        await page.ToggleTrainingCommand.ExecuteAsync(null);
        Assert.Empty(game.SentCommands);
    }

    [Fact]
    public async Task RuntimeReplacement_ClearsTrainingStateAndPendingSelection()
    {
        var (_, session, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        page.SelectSkillOnActivation("defense");
        var replacement = new FakeGame
        {
            QueryHandler = query => query is GetActivityCatalogQuery
                ? Catalog()
                : throw new NotSupportedException()
        };
        replacement.Publish(FakeGame.CreateView(
            player: DefaultPlayer(),
            unlocked: [UnlockIds.ActivitiesLearn],
            activity: null));

        session.Replace(replacement);

        Assert.Empty(page.Venues);
        Assert.Null(page.SelectedVenue);
        Assert.Equal("strength", page.SelectedSkill?.SkillId);
        Assert.False(Skill(page, "defense").IsSelected);
        Assert.False(Skill(page, "strength").IsTraining);
        Assert.Equal("Start strength training", page.ActionLabel);
        Assert.Equal("Biometric scan", page.Title);
        Assert.Equal(string.Empty, page.StatusText);
        Assert.False(page.ToggleTrainingCommand.CanExecute(null));
    }

    [Fact]
    public async Task PrestigeReload_KeepsSelectedSkill()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectSkillCommand.Execute("dexterity");

        game.Emit(new PrestigeCompleted(1));

        Assert.Equal("dexterity", page.SelectedSkill?.SkillId);
        Assert.True(Skill(page, "dexterity").IsSelected);
        Assert.Equal("Start dexterity training", page.ActionLabel);
    }

    [Fact]
    public void ShippedGymCourses_UseSinglePositiveBodySkill()
    {
        var content = new ContentLoader().LoadDefault().Content;
        var bodySkills = new[]
        {
            SkillIds.Strength,
            SkillIds.Defense,
            SkillIds.Dexterity,
            SkillIds.Agility
        };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var gymCourses = content.Courses.Where(course => course.Kind == FacilityKind.Gym).ToArray();

        Assert.NotEmpty(gymCourses);
        foreach (var course in gymCourses)
        {
            var positives = course.ExperiencePerSecond
                .Where(pair => pair.Value > 0d)
                .Select(pair => pair.Key)
                .ToArray();
            var skill = Assert.Single(positives);
            Assert.Contains(skill, bodySkills);
            seen.Add(skill);
        }

        Assert.All(bodySkills, skill => Assert.Contains(skill, seen));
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
