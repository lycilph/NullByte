using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class CrimePageViewModelTests
{
    private static ImmutableDictionary<string, double> Map(params (string Key, double Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static CourseQueryResult Course(
        string id,
        string name,
        FacilityKind kind,
        params CourseOfferQueryResult[] offers) =>
        new(id, name, kind, 10m, [], offers.ToImmutableArray());

    private static CourseOfferQueryResult Offer(
        string facilityId,
        string skillId,
        double rate) =>
        new(facilityId, 10m, Map((skillId, rate)));

    private static ActivityCatalogQueryResult Catalog(
        params CrimeQueryResult[] crimes)
    {
        var crimeList = crimes.Length > 0
            ? crimes
            :
            [
                Crime("alpha", "Alpha Job", 0.5d, 1000m, 10d,
                    Map((SkillIds.Strength, 1d), (SkillIds.Dexterity, 3d)),
                    Map((SkillIds.Strength, 10d), (SkillIds.Dexterity, 5d)),
                    Map((SkillIds.Strength, 2d), (SkillIds.Dexterity, 1d))),
                Crime("gamma", "Gamma Job", 0.9d, 1000m, 20d,
                    Map((SkillIds.Agility, 1d)),
                    Map((SkillIds.Agility, 4d)),
                    Map((SkillIds.Agility, 1d))),
                Crime("beta", "Beta Job", 0.2d, 2000m, 10d,
                    Map((SkillIds.Defense, 1d)),
                    Map((SkillIds.Defense, 8d)),
                    Map((SkillIds.Defense, 2d))),
                Crime("delta", "Delta Job", 0.1d, 500m, 10d,
                    Map((SkillIds.Hacking, 1d)),
                    Map((SkillIds.Hacking, 2d)),
                    Map((SkillIds.Hacking, 1d)))
            ];
        return new ActivityCatalogQueryResult(
            [
                new FacilityQueryResult("iron-gym", "Iron Gym", FacilityKind.Gym, 1d, 1m),
                new FacilityQueryResult("rothman-university", "Rothman University", FacilityKind.University, 1d, 1m)
            ],
            [
                Course("strength", "Strength", FacilityKind.Gym,
                    Offer("iron-gym", SkillIds.Strength, 1d)),
                Course("defense", "Defense", FacilityKind.Gym,
                    Offer("iron-gym", SkillIds.Defense, 1d)),
                Course("dexterity", "Dexterity", FacilityKind.Gym,
                    Offer("iron-gym", SkillIds.Dexterity, 1d)),
                Course("agility", "Agility", FacilityKind.Gym,
                    Offer("iron-gym", SkillIds.Agility, 1d)),
                Course("hacking", "Hacking", FacilityKind.University,
                    Offer("rothman-university", SkillIds.Hacking, 2d))
            ],
            [],
            crimeList.ToImmutableArray());
    }

    private static CrimeQueryResult Crime(
        string id,
        string name,
        double chance,
        decimal money,
        double durationSeconds,
        ImmutableDictionary<string, double> weights,
        ImmutableDictionary<string, double>? successXp = null,
        ImmutableDictionary<string, double>? failureXp = null) =>
        new(
            id,
            name,
            $"{name} description.",
            TimeSpan.FromSeconds(durationSeconds),
            chance,
            money,
            successXp ?? Map((SkillIds.Strength, 1d)),
            failureXp ?? Map((SkillIds.Strength, 0.5d)),
            weights);

    private static PlayerView Player() =>
        new(
            1000m,
            "home",
            "home",
            string.Empty,
            14,
            500d,
            0d,
            600d,
            Skills:
            [
                new SkillView(SkillIds.Strength, 12, 150d, 100d, 200d),
                new SkillView(SkillIds.Defense, 9, 120d, 100d, 200d),
                new SkillView(SkillIds.Dexterity, 15, 30d, 0d, 60d),
                new SkillView(SkillIds.Agility, 11, 10d, 0d, 40d),
                new SkillView(SkillIds.Hacking, 14, 500d, 0d, 600d),
                new SkillView(SkillIds.Charisma, 5, 0d, 0d, 100d)
            ]);

    private static ActivityView CrimeActivity(
        string crimeId,
        string name,
        TimeSpan elapsed,
        decimal moneyEarned = 0m,
        int attempts = 0,
        int successes = 0,
        ActivityMode mode = ActivityMode.Focused) =>
        TestActivity.View(
            new ActivityTarget.Crime(crimeId),
            new ActivityLabelView(name, string.Empty),
            mode,
            elapsed,
            moneyEarned: moneyEarned,
            attempts: attempts,
            successes: successes);

    private static (FakeGame Game, GameSession Session, ActivityPresenter Activity, CrimePageViewModel Page, List<IDisposable> Disposables)
        Create(
            Func<ActivityCatalogQueryResult>? catalog = null,
            ActivityView? initialActivity = null,
            bool learnUnlocked = true,
            bool crimeUnlocked = true,
            Func<string, Task<bool>>? showTraining = null,
            Func<string, Task<bool>>? showStudy = null)
    {
        var game = new FakeGame();
        var resolvedCatalog = catalog ?? (() => Catalog());
        game.QueryHandler = query => query is GetActivityCatalogQuery
            ? resolvedCatalog()
            : throw new NotSupportedException();
        var unlocks = ImmutableArray.CreateBuilder<string>();
        if (learnUnlocked)
            unlocks.Add(UnlockIds.ActivitiesLearn);
        if (crimeUnlocked)
            unlocks.Add(UnlockIds.ActivitiesCrime);
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: unlocks.ToImmutable(),
            activity: initialActivity));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new CrimePageViewModel(
            session,
            activity,
            new ImmediateDispatcher(),
            showTraining ?? (_ => Task.FromResult(true)),
            showStudy ?? (_ => Task.FromResult(true)));
        return (game, session, activity, page, [page, activity, session]);
    }

    private static void Publish(FakeGame game, ActivityView? activity) =>
        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime],
            activity: activity));

    [Fact]
    public async Task ApplyCatalog_SortsJobsShowsFocusedEstimateDossierOddsAndWeakSpot()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["alpha", "gamma", "beta", "delta"], page.Crimes.Select(crime => crime.Id));
        Assert.Equal("alpha", page.SelectedCrime?.Id);
        Assert.True(page.Crimes[0].IsSelected);
        Assert.Equal("Low risk", page.Crimes[0].RiskText);
        Assert.Equal("Medium risk", page.Crimes[2].RiskText);
        Assert.Equal("High risk", page.Crimes[3].RiskText);

        Assert.Equal("Dossier: Alpha Job", page.Title);
        Assert.Equal("Alpha Job", page.SelectedCrimeName);
        Assert.Equal("Alpha Job description.", page.SelectedCrimeDescription);
        Assert.Equal("Low risk", page.RiskText);
        Assert.Equal("50%", page.SuccessChanceText);
        Assert.Equal("$1000", page.PayoutText);
        Assert.Equal("10 s", page.DurationText);
        Assert.Equal("$50/s", page.AveragePayoutText);
        Assert.Contains("Strength", page.SuccessXpText);
        Assert.Contains("Strength", page.FailureXpText);

        Assert.Equal(["dexterity", "strength"], page.Odds.Select(odds => odds.SkillId));
        Assert.Equal("level 15", page.Odds[0].LevelText);
        Assert.Equal("75%", page.Odds[0].WeightShareText);
        Assert.Equal("level 12", page.Odds[1].LevelText);
        Assert.Equal("25%", page.Odds[1].WeightShareText);

        Assert.True(page.HasWeakSpot);
        Assert.Equal("Train Dexterity", page.WeakSpotActionLabel);
        Assert.Contains("Dexterity", page.WeakSpotText);
        Assert.Contains("75%", page.WeakSpotText);
        Assert.Contains("Dexterity", page.WeakSpotDetail);
        Assert.Equal("Start job", page.ActionLabel);
        Assert.True(page.ToggleCrimeCommand.CanExecute(null));
        Assert.False(page.ShowAttemptBar);
        Assert.False(page.ShowActualEarned);
        Assert.Contains("Alpha Job", page.StatusText);
        Assert.Contains("Focused estimate", page.StatusText);
    }

    [Fact]
    public async Task ToggleCrime_StartSubmitsDefaultRepeatingFocusedCommandAndShowsRejections()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<CrimeStartResult>.Success(new CrimeStartResult("alpha", ActivityMode.Focused)));

        await page.ToggleCrimeCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<StartCrimeCommand>(sent.Command);
        Assert.Equal("alpha", command.CrimeId);
        Assert.Equal(ActivityMode.Focused, command.Mode);
        Assert.True(command.Repeat);
        Assert.False(page.IsBusy);

        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<CrimeStartResult>.Rejected("busy", "Another job blocks this."));
        await page.ToggleCrimeCommand.ExecuteAsync(null);
        Assert.Equal("Another job blocks this.", page.StatusText);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task RunningSelectedCrime_ShowsAttemptProgressActualEarnedAndAborts()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        await page.ActivateAsync();

        Publish(game, CrimeActivity("alpha", "Alpha Job", TimeSpan.FromSeconds(3), 750m, attempts: 1, successes: 2));

        Assert.True(page.IsSelectedCrimeRunning);
        Assert.True(page.ShowAttemptBar);
        Assert.Equal(0.3d, page.AttemptProgress, 6);
        Assert.Equal("Attempt 2, 3.0 s of 10 s", page.AttemptText);
        Assert.True(page.ShowActualEarned);
        Assert.Contains("$750", page.ActualEarnedText);
        Assert.Contains("2 successes", page.ActualEarnedText);
        Assert.Equal("Abort job", page.ActionLabel);
        Assert.True(page.ToggleCrimeCommand.CanExecute(null));
        Assert.Contains("Job running, repeats until stopped", page.StatusText);
        Assert.Contains("Focused estimates", page.StatusText);
        Assert.Contains("$750", page.StatusText);
        Assert.True(page.Crimes.Single(crime => crime.Id == "alpha").IsRunning);

        Publish(game, CrimeActivity("alpha", "Alpha Job", TimeSpan.FromSeconds(10), 750m, attempts: 1, successes: 2));
        Assert.Equal(0d, page.AttemptProgress, 6);
        Assert.Equal("Attempt 2, 0.0 s of 10 s", page.AttemptText);

        await page.ToggleCrimeCommand.ExecuteAsync(null);
        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        Assert.IsType<StopActivityCommand>(sent.Command);

        Publish(game, null);
        Assert.False(page.IsSelectedCrimeRunning);
        Assert.False(page.ShowAttemptBar);
        Assert.False(page.ShowActualEarned);
        Assert.Equal("Start job", page.ActionLabel);
        Assert.True(page.ToggleCrimeCommand.CanExecute(null));
    }

    [Fact]
    public async Task SelectedAndRunningDifferentJobs_HidesAttemptBarDisablesStartAndNamesRunningJob()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Publish(game, CrimeActivity("beta", "Beta Job", TimeSpan.FromSeconds(2), 50m, attempts: 0, successes: 1));
        page.SelectCrimeCommand.Execute(page.Crimes.Single(crime => crime.Id == "alpha"));

        Assert.Equal("alpha", page.SelectedCrime?.Id);
        Assert.False(page.IsSelectedCrimeRunning);
        Assert.False(page.ShowAttemptBar);
        Assert.Equal("Start job", page.ActionLabel);
        Assert.False(page.ToggleCrimeCommand.CanExecute(null));
        Assert.Contains("Another activity is running", page.StatusText);
        Assert.Contains("Beta Job", page.StatusText);
        Assert.True(page.Crimes.Single(crime => crime.Id == "beta").IsRunning);

        page.SelectCrimeCommand.Execute(page.Crimes.Single(crime => crime.Id == "beta"));

        Assert.Equal("beta", page.SelectedCrime?.Id);
        Assert.True(page.IsSelectedCrimeRunning);
        Assert.True(page.ShowAttemptBar);
        Assert.Equal(0.2d, page.AttemptProgress, 6);
        Assert.Equal("Abort job", page.ActionLabel);
        Assert.True(page.ToggleCrimeCommand.CanExecute(null));
    }

    [Fact]
    public async Task ActivationWithRunningCrime_SelectsRunningJobAndOtherActivityDisablesStart()
    {
        var (game, _, _, page, disposables) = Create(
            initialActivity: CrimeActivity("beta", "Beta Job", TimeSpan.FromSeconds(2), mode: ActivityMode.Background));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("beta", page.SelectedCrime?.Id);
        Assert.True(page.IsSelectedCrimeRunning);
        Assert.True(page.ShowAttemptBar);
        Assert.True(page.IsRunningOnThisPage);

        Publish(game, TestActivity.View(
            new ActivityTarget.Study("hacking", "rothman-university"),
            new ActivityLabelView("Hacking", "Rothman University")));
        Assert.False(page.IsSelectedCrimeRunning);
        Assert.Equal("Start job", page.ActionLabel);
        Assert.False(page.ToggleCrimeCommand.CanExecute(null));
        Assert.Contains("Another activity is running", page.StatusText);
        Assert.Contains("Hacking", page.StatusText);
    }

    [Fact]
    public async Task WeakSpot_RoutesTrainingStudyHiddenAndUnlockGatedCases()
    {
        string? trainingRequested = null;
        string? studyRequested = null;
        var (_, _, _, page, disposables) = Create(
            showTraining: skillId =>
            {
                trainingRequested = skillId;
                return Task.FromResult(true);
            },
            showStudy: skillId =>
            {
                studyRequested = skillId;
                return Task.FromResult(true);
            });
        using var __ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Assert.Equal("Train Dexterity", page.WeakSpotActionLabel);
        Assert.True(page.UseWeakSpotCommand.CanExecute(null));
        await page.UseWeakSpotCommand.ExecuteAsync(null);
        Assert.Equal(SkillIds.Dexterity, trainingRequested);
        Assert.Null(studyRequested);

        var studyCatalog = Catalog(
            Crime("study-job", "Study Job", 0.5d, 500m, 10d,
                Map((SkillIds.Hacking, 2d), (SkillIds.Defense, 0.5d)),
                Map((SkillIds.Hacking, 3d)),
                Map((SkillIds.Hacking, 1d))));
        var (_, _, _, studyPage, studyDisposables) = Create(catalog: () => studyCatalog, showStudy: skillId =>
        {
            studyRequested = skillId;
            return Task.FromResult(true);
        });
        using var ___ = new DisposeAll(studyDisposables);
        await studyPage.ActivateAsync();
        Assert.True(studyPage.HasWeakSpot);
        Assert.Equal("Study Hacking", studyPage.WeakSpotActionLabel);
        await studyPage.UseWeakSpotCommand.ExecuteAsync(null);
        Assert.Equal(SkillIds.Hacking, studyRequested);

        var hiddenCatalog = Catalog(
            Crime("hidden-job", "Hidden Job", 0.5d, 500m, 10d,
                Map((SkillIds.Charisma, 1d))));
        var (_, _, _, hiddenPage, hiddenDisposables) = Create(catalog: () => hiddenCatalog);
        using var ____ = new DisposeAll(hiddenDisposables);
        await hiddenPage.ActivateAsync();
        Assert.False(hiddenPage.HasWeakSpot);
        Assert.Equal(string.Empty, hiddenPage.WeakSpotActionLabel);
        Assert.False(hiddenPage.UseWeakSpotCommand.CanExecute(null));

        var (_, _, _, lockedPage, lockedDisposables) = Create(learnUnlocked: false);
        using var _____ = new DisposeAll(lockedDisposables);
        await lockedPage.ActivateAsync();
        Assert.False(lockedPage.HasWeakSpot);
        Assert.False(lockedPage.UseWeakSpotCommand.CanExecute(null));
    }

    [Fact]
    public async Task WeakSpot_IsDisabledWhileFocusedActivityBlocksNavigation()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        Assert.True(page.UseWeakSpotCommand.CanExecute(null));

        Publish(game, CrimeActivity("alpha", "Alpha Job", TimeSpan.FromSeconds(1), mode: ActivityMode.Focused));
        Assert.False(page.UseWeakSpotCommand.CanExecute(null));

        Publish(game, CrimeActivity("alpha", "Alpha Job", TimeSpan.FromSeconds(1), mode: ActivityMode.Background));
        Assert.True(page.UseWeakSpotCommand.CanExecute(null));
    }

    [Fact]
    public async Task CatalogReload_PreservesSelectedCrimeByIdAndUpdatesWeakSpotAvailability()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectCrimeCommand.Execute(page.Crimes.Single(crime => crime.Id == "gamma"));

        var reloaded = Catalog(
            Crime("gamma", "Gamma Job", 0.9d, 2200m, 20d, Map((SkillIds.Agility, 1d))),
            Crime("alpha", "Alpha Job", 0.5d, 1000m, 10d, Map((SkillIds.Strength, 1d))));
        game.QueryHandler = query => query is GetActivityCatalogQuery
            ? reloaded
            : throw new NotSupportedException();
        game.Emit(new SkillLevelGained(SkillIds.Agility, 10, 11));

        Assert.Equal("gamma", page.SelectedCrime?.Id);
        Assert.Equal(["gamma", "alpha"], page.Crimes.Select(crime => crime.Id));
        Assert.Contains("90%", page.SuccessChanceText);
        Assert.Equal("Train Agility", page.WeakSpotActionLabel);
    }

    [Fact]
    public async Task RuntimeReplacement_ResetsSelectionAndRebuildsFromReplacementRuntime()
    {
        var (_, session, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectCrimeCommand.Execute(page.Crimes.Single(crime => crime.Id == "beta"));

        var replacement = new FakeGame();
        replacement.QueryHandler = query => query is GetActivityCatalogQuery
            ? Catalog(
                Crime("fresh", "Fresh Job", 0.5d, 1000m, 10d, Map((SkillIds.Strength, 1d))))
            : throw new NotSupportedException();
        replacement.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime]));

        session.Replace(replacement);

        Assert.Equal(["fresh"], page.Crimes.Select(crime => crime.Id));
        Assert.Equal("fresh", page.SelectedCrime?.Id);
        Assert.Equal("Fresh Job", page.SelectedCrimeName);
        Assert.Equal("Dossier: Fresh Job", page.Title);
        Assert.Equal("Start job", page.ActionLabel);
        Assert.True(page.HasWeakSpot);
        Assert.False(page.ShowAttemptBar);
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
