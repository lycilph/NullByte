using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class WorkPageViewModelTests
{
    private static ImmutableDictionary<string, double> Map(params (string Key, double Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static ImmutableDictionary<string, int> Skills(params (string Key, int Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static CompanyRankQueryResult Rank(
        string id,
        string name,
        string careerId = "software",
        double salary = 10d,
        double focusedReputation = 0.01d,
        double requiredReputation = 0d,
        ImmutableDictionary<string, int>? requiredSkills = null,
        ImmutableDictionary<string, double>? weights = null,
        bool isCurrent = false) =>
        new(
            id,
            name,
            careerId,
            (decimal)salary,
            focusedReputation,
            Map((SkillIds.Hacking, 0.4d), (SkillIds.Charisma, 0.1d)),
            requiredSkills ?? ImmutableDictionary<string, int>.Empty,
            requiredReputation,
            requiredReputation > 0d || (requiredSkills is { Count: > 0 })
                ? "Requirements text"
                : "No additional requirements",
            isCurrent,
            salary,
            focusedReputation,
            weights ?? Map((SkillIds.Hacking, 85d), (SkillIds.Charisma, 15d)));

    private static CompanyCareerQueryResult SoftwareCareer(
        bool employedCurrent = false,
        string currentRankId = "junior") => new(
        "software",
        "Software",
        [
            Rank("intern", "Software Intern", isCurrent: employedCurrent && currentRankId == "intern", salary: 4d, focusedReputation: 0.003d),
            Rank(
                "junior",
                "Junior Developer",
                salary: 10d,
                focusedReputation: 0.007d,
                requiredReputation: 100d,
                requiredSkills: Skills((SkillIds.Hacking, 25)),
                isCurrent: employedCurrent && currentRankId == "junior"),
            Rank(
                "developer",
                "Software Developer",
                salary: 25d,
                focusedReputation: 0.02d,
                requiredReputation: 500d,
                requiredSkills: Skills((SkillIds.Hacking, 75), (SkillIds.Charisma, 10)),
                isCurrent: employedCurrent && currentRankId == "developer")
        ]);

    private static CompanyCareerQueryResult SecurityCareer(bool employedCurrent = false) => new(
        "security",
        "Security",
        [
            Rank("trainee", "Security Trainee", "security", 3d, 0.004d, weights: Map((SkillIds.Strength, 100d))),
            Rank(
                "guard",
                "Security Guard",
                "security",
                8d,
                0.008d,
                100d,
                Skills((SkillIds.Strength, 10)),
                Map((SkillIds.Strength, 100d)),
                employedCurrent)
        ]);

    private static CompanyQueryResult Pixelworks(
        bool employed = false,
        string currentCareerId = "",
        string currentRankId = "",
        double reputation = 0d) =>
        new(
            "pixelworks",
            "Pixelworks",
            "Budget software for a city that runs on it.",
            reputation,
            employed,
            currentCareerId,
            currentRankId,
            employed
                ? [SoftwareCareer(employedCurrent: currentCareerId == "software", currentRankId: currentRankId), SecurityCareer(employedCurrent: currentCareerId == "security")]
                : [SoftwareCareer(), SecurityCareer()]);

    private static CompanyQueryResult Ironclad() => new(
        "ironclad-systems",
        "Ironclad Systems",
        "Security contracts and steady hours.",
        0d,
        false,
        "",
        "",
        [SoftwareCareer(), SecurityCareer()]);

    private static ActivityCatalogQueryResult Catalog(
        bool employed = false,
        string currentCareerId = "",
        string currentRankId = "",
        double reputation = 0d) =>
        new(
            [],
            [],
            [Pixelworks(employed, currentCareerId, currentRankId, reputation), Ironclad()],
            []);

    private static PlayerView Player(
        int hacking = 38,
        int charisma = 7,
        int strength = 8) =>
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
            Skills: [
                new SkillView(SkillIds.Hacking, hacking, 0d, 0d, 100d),
                new SkillView(SkillIds.Charisma, charisma, 0d, 0d, 100d),
                new SkillView(SkillIds.Strength, strength, 0d, 0d, 100d)
            ]);

    private static ActivityView WorkActivity(
        string companyId,
        string careerId = "software",
        string rankId = "junior",
        TimeSpan? elapsed = null,
        decimal moneyEarned = 0m,
        double reputationGained = 0d,
        ImmutableDictionary<string, double>? experience = null,
        ActivityMode mode = ActivityMode.Focused) =>
        new(
            new ActivityTarget.CompanyWork(companyId, careerId, rankId),
            new ActivityLabelView(companyId, rankId),
            mode,
            elapsed ?? TimeSpan.Zero,
            0m,
            moneyEarned,
            0d,
            reputationGained,
            experience ?? ImmutableDictionary<string, double>.Empty,
            0,
            0);

    private static (
        FakeGame Game,
        GameSession Session,
        ActivityPresenter Activity,
        WorkPageViewModel Page,
        List<IDisposable> Disposables)
        Create(
            Func<ActivityCatalogQueryResult>? catalog = null,
            ActivityView? initialActivity = null,
            PlayerView? player = null,
            bool unlocked = true)
    {
        var game = new FakeGame();
        var resolvedCatalog = catalog ?? (() => Catalog());
        game.QueryHandler = query => query is GetActivityCatalogQuery
            ? resolvedCatalog()
            : throw new NotSupportedException();
        var unlocks = unlocked
            ? ImmutableArray.Create(UnlockIds.ActivitiesWork)
            : ImmutableArray<string>.Empty;
        game.Publish(FakeGame.CreateView(
            player: player ?? Player(),
            unlocked: unlocks,
            activity: initialActivity));
        var session = new GameSession(game);
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var page = new WorkPageViewModel(session, activity, new ImmediateDispatcher());
        return (game, session, activity, page, [page, activity, session]);
    }

    [Fact]
    public async Task ApplyCatalog_Unemployed_MapsCompaniesEntryRankLedgerAndLadder()
    {
        var (_, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["pixelworks", "ironclad-systems"], page.Companies.Select(company => company.Id));
        Assert.Equal("Not employed", page.Companies[0].DetailText);
        Assert.Equal("Not employed", page.Companies[1].DetailText);
        Assert.Equal("pixelworks", page.SelectedCompany?.Id);
        Assert.Equal(["software", "security"], page.Careers.Select(career => career.Id));
        Assert.Equal("software", page.SelectedCareer?.Id);
        Assert.Equal("Career ladder: Pixelworks", page.Title);
        Assert.Equal("Pixelworks", page.CompanyName);
        Assert.Equal("PI", page.CompanyMonogram);
        Assert.True(page.ShowCompanyDescription);
        Assert.Equal("NOT EMPLOYED", page.EmploymentStatusText);
        Assert.Equal("No current position", page.RoleText);
        Assert.Equal("Company reputation 0", page.BadgeReputationText);
        Assert.Contains("Pixelworks", page.BadgeAutomationName);
        Assert.Contains("not employed", page.BadgeAutomationName);

        Assert.Equal("OFFER PREVIEW · SOFTWARE INTERN · FOCUSED ESTIMATES", page.LedgerKicker);
        Assert.Equal("$4/s", page.SalaryText);
        Assert.Equal("+0.003/s", page.ReputationRateText);
        Assert.Equal("Hacking +0.4 XP/s · Charisma +0.1 XP/s", page.SkillRatesText);
        Assert.Equal("Hacking 85% · Charisma 15%", page.WeightsText);

        Assert.Equal(["intern", "junior", "developer"], page.Ranks.Select(rank => rank.Id));
        Assert.Equal("ENTRY", page.Ranks[0].StatusText);
        Assert.Equal("UPCOMING", page.Ranks[1].StatusText);
        Assert.True(page.Ranks[0].IsEntry);
        Assert.Equal("$25/s", page.Ranks[2].SalaryText);
        Assert.False(page.HasPromotionBlock);
        Assert.Equal("Apply for Software", page.ActionLabel);
        Assert.True(page.ToggleWorkCommand.CanExecute(null));
        Assert.Contains("apply as Software Intern", page.StatusText);
        Assert.Contains("Focused offer preview", page.StatusText);
        Assert.False(page.ShowShiftLedger);
    }

    [Fact]
    public async Task ApplyCatalog_Employed_ShowsCurrentRankPromotionProgressAndClockIn()
    {
        var (_, _, _, page, disposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 140d),
            player: Player(hacking: 38, charisma: 7));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("Employed · Junior Developer", page.Companies[0].DetailText);
        Assert.Equal("EMPLOYED", page.EmploymentStatusText);
        Assert.Equal("Software · Junior Developer", page.RoleText);
        Assert.Equal("Company reputation 140", page.BadgeReputationText);
        Assert.Equal("COMPENSATION · FOCUSED ESTIMATES", page.LedgerKicker);
        Assert.Equal("$10/s", page.SalaryText);
        Assert.Equal("+0.007/s", page.ReputationRateText);
        Assert.Equal("Clock in", page.ActionLabel);
        Assert.True(page.ToggleWorkCommand.CanExecute(null));

        Assert.Equal("PASSED", page.Ranks[0].StatusText);
        Assert.Equal("CURRENT", page.Ranks[1].StatusText);
        Assert.Equal("NEXT", page.Ranks[2].StatusText);
        Assert.False(page.Ranks[1].ShowRequirements);
        Assert.False(page.Ranks[2].ShowRequirements);
        Assert.True(page.Ranks[0].ShowRequirements);

        Assert.True(page.HasPromotionBlock);
        Assert.Equal("NEXT · SOFTWARE DEVELOPER", page.PromotionTitle);
        Assert.Equal(3, page.PromotionRequirements.Count);
        Assert.Equal("Pixelworks reputation", page.PromotionRequirements[0].Label);
        Assert.Equal("140 / 500 · needs 360", page.PromotionRequirements[0].ValueText);
        Assert.Equal("Hacking", page.PromotionRequirements[1].Label);
        Assert.Equal("38 / 75 · needs 37", page.PromotionRequirements[1].ValueText);
        Assert.Equal("Charisma", page.PromotionRequirements[2].Label);
        Assert.Equal("7 / 10 · needs 3", page.PromotionRequirements[2].ValueText);
        Assert.False(page.HasPromotionNote);
        Assert.Contains("Next: Software Developer", page.StatusText);
    }

    [Fact]
    public async Task ApplyCatalog_PromotionRequirementsMetOrTopRank_ShowsNotes()
    {
        var (_, _, _, page, disposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "developer", reputation: 600d),
            player: Player(hacking: 100, charisma: 20));
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Assert.False(page.HasPromotionBlock);
        Assert.True(page.HasPromotionNote);
        Assert.Equal("Top of the ladder — no further promotion.", page.PromotionNote);
        Assert.Contains("Top rank reached", page.StatusText);

        var (_, _, _, page2, disposables2) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 600d),
            player: Player(hacking: 100, charisma: 20));
        using var ___ = new DisposeAll(disposables2);
        await page2.ActivateAsync();

        Assert.True(page2.HasPromotionBlock);
        Assert.True(page2.HasPromotionNote);
        Assert.Equal("Requirements met — clock in to promote.", page2.PromotionNote);
        Assert.All(page2.PromotionRequirements, requirement => Assert.True(requirement.IsMet));
    }

    [Fact]
    public async Task ToggleWork_NotEmployed_SubmitsApplyAndShowsRejection()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<CompanyEmploymentResult>.Success(new CompanyEmploymentResult("pixelworks", "software", "intern")));

        await page.ToggleWorkCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<ApplyForCompanyCommand>(sent.Command);
        Assert.Equal("pixelworks", command.CompanyId);
        Assert.Equal("software", command.CareerId);
        Assert.False(page.IsBusy);

        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<CompanyEmploymentResult>.Rejected("company-already-employed", "You already work for Pixelworks."));
        await page.ToggleWorkCommand.ExecuteAsync(null);
        Assert.Equal("You already work for Pixelworks.", page.StatusText);
    }

    [Fact]
    public async Task ToggleWork_Employed_SubmitsFocusedCompanyWorkAndStopUsesSharedPresenter()
    {
        var (game, _, _, page, disposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 140d));
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<CompanyWorkStartResult>.Success(
                new CompanyWorkStartResult("pixelworks", "software", "junior", ActivityMode.Focused)));

        await page.ToggleWorkCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<StartCompanyWorkCommand>(sent.Command);
        Assert.Equal("pixelworks", command.CompanyId);
        Assert.Equal("software", command.CareerId);
        Assert.Equal(ActivityMode.Focused, command.Mode);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork],
            activity: WorkActivity("pixelworks", "software", "junior")));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));

        Assert.True(page.IsClockedIn);
        Assert.Equal("Clock out", page.ActionLabel);
        await page.ToggleWorkCommand.ExecuteAsync(null);

        Assert.Equal(2, game.SentCommands.Count);
        var stop = Assert.IsType<StopActivityCommand>(game.SentCommands[^1].Command);
        Assert.Equal(Actor.Ui, game.SentCommands[^1].Actor);
        Assert.NotNull(stop);
    }

    [Fact]
    public async Task RunningSelectedCompany_ShowsActualShiftLedger()
    {
        var (game, _, _, page, disposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 140d),
            initialActivity: WorkActivity(
                "pixelworks",
                "software",
                "junior",
                elapsed: TimeSpan.FromSeconds(102),
                moneyEarned: 1020.50m,
                reputationGained: 0.7d,
                experience: Map((SkillIds.Hacking, 40.8d), (SkillIds.Charisma, 10.2d)),
                mode: ActivityMode.Background));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.True(page.IsClockedIn);
        Assert.True(page.IsRunningOnThisPage);
        Assert.True(page.ShowShiftLedger);
        Assert.Equal("● ON SHIFT · 01:42", page.ShiftHeadingText);
        Assert.Equal("BACKGROUND", page.ShiftModeText);
        Assert.Equal("$1,020.50", page.ShiftEarnedText);
        Assert.Equal("+0.7", page.ShiftReputationText);
        Assert.Contains("40.8 Hacking XP", page.ShiftXpText);
        Assert.Contains("10.2 Charisma XP", page.ShiftXpText);
        Assert.Equal("ON SHIFT", page.EmploymentStatusText);
        Assert.Equal("On shift · Junior Developer", page.Companies[0].DetailText);
        Assert.Contains("On shift at Pixelworks as Junior Developer", page.StatusText);

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork],
            activity: null));
        Assert.False(page.IsClockedIn);
        Assert.False(page.ShowShiftLedger);
        Assert.Equal("EMPLOYED", page.EmploymentStatusText);
        Assert.Equal("Clock in", page.ActionLabel);
    }

    [Fact]
    public async Task OtherActivityOrOtherCareer_DisablesActionAndNamesRunning()
    {
        var (game, _, _, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork],
            activity: TestActivity.View(
                new ActivityTarget.Study("algorithms", "rothman-university"),
                new ActivityLabelView("Algorithms", "Rothman University"))));

        Assert.False(page.ToggleWorkCommand.CanExecute(null));
        Assert.False(page.ShowShiftLedger);
        Assert.Equal("Apply for Software", page.ActionLabel);
        Assert.Contains("Another activity is running", page.StatusText);
        Assert.Contains("Algorithms", page.StatusText);

        var (_, _, _, employedPage, employedDisposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 140d));
        using var __ = new DisposeAll(employedDisposables);
        await employedPage.ActivateAsync();
        employedPage.SelectCareerCommand.Execute(employedPage.Careers.Single(career => career.Id == "security"));

        Assert.Equal("Already employed", employedPage.ActionLabel);
        Assert.False(employedPage.ToggleWorkCommand.CanExecute(null));
        Assert.Equal("Employed in Software", employedPage.CareerNote);
        Assert.True(employedPage.HasCareerNote);
        Assert.Equal("CAREER PREVIEW · SECURITY TRAINEE · FOCUSED ESTIMATES", employedPage.LedgerKicker);
        Assert.Equal("You already work at Pixelworks in Software.", employedPage.StatusText);
        Assert.Equal("Software · Junior Developer", employedPage.RoleText);
        Assert.All(employedPage.Ranks, rank => Assert.Equal("UPCOMING", rank.StatusText));
    }

    [Fact]
    public async Task ActivationWithRunningWork_SelectsRunningCompanyAndCareerBeforeOrAfterCatalog()
    {
        var (_, _, _, page, disposables) = Create(
            catalog: () => Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: 140d),
            initialActivity: WorkActivity("ironclad-systems", "software", "intern"));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("ironclad-systems", page.SelectedCompany?.Id);
        Assert.Equal("software", page.SelectedCareer?.Id);
        Assert.True(page.IsClockedIn);
        Assert.True(page.ShowShiftLedger);
        Assert.Contains("On shift at Ironclad Systems as Software Intern.", page.StatusText);
    }

    [Fact]
    public async Task SelectionPersistsAcrossReloadAndRuntimeReplacementClearsState()
    {
        var catalog = Catalog();
        var (game, session, _, page, disposables) = Create(catalog: () => catalog);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectCompanyCommand.Execute(page.Companies.Single(company => company.Id == "ironclad-systems"));
        page.SelectCareerCommand.Execute(page.Careers.Single(career => career.Id == "security"));
        Assert.Equal("ironclad-systems", page.SelectedCompany?.Id);
        Assert.Equal("security", page.SelectedCareer?.Id);
        Assert.Equal("Career ladder: Ironclad Systems", page.Title);

        game.Emit(new CompanyHired("pixelworks", "software", "intern"));
        Assert.Equal("ironclad-systems", page.SelectedCompany?.Id);
        Assert.Equal("security", page.SelectedCareer?.Id);

        var replacement = new FakeGame();
        replacement.QueryHandler = query => query is GetActivityCatalogQuery
            ? Catalog()
            : throw new NotSupportedException();
        replacement.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork]));
        session.Replace(replacement);

        Assert.Equal("pixelworks", page.SelectedCompany?.Id);
        Assert.Equal("software", page.SelectedCareer?.Id);
        Assert.Equal("Career ladder: Pixelworks", page.Title);
        Assert.False(page.IsClockedIn);
        Assert.False(page.ShowShiftLedger);
    }

    [Fact]
    public async Task CompanyEventsAndSkillChanges_ReloadCatalogAndRefreshPromotion()
    {
        var queries = 0;
        var reputation = 140d;
        var (game, _, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return Catalog(employed: true, currentCareerId: "software", currentRankId: "junior", reputation: reputation);
            },
            player: Player(hacking: 38, charisma: 7));
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        Assert.Equal(1, queries);
        Assert.Equal("38 / 75 · needs 37", page.PromotionRequirements[1].ValueText);

        reputation = 500d;
        game.Emit(new CompanyPromoted("pixelworks", "software", "junior", "developer"));
        Assert.Equal(2, queries);
        Assert.Equal("500 / 500 · met", page.PromotionRequirements[0].ValueText);

        game.Publish(FakeGame.CreateView(
            player: Player(hacking: 75, charisma: 7),
            unlocked: [UnlockIds.ActivitiesWork]));
        game.Emit(new SkillLevelGained(SkillIds.Hacking, 38, 75));
        Assert.Equal(3, queries);
        Assert.Equal("75 / 75 · met", page.PromotionRequirements[1].ValueText);
    }

    [Fact]
    public async Task SharedPresenterStatusAndBusy_AreSurfacedAndPreventStart()
    {
        var (game, _, activity, page, disposables) = Create();
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Rejected("nope", "Shared rejection."));

        game.Publish(FakeGame.CreateView(
            player: Player(),
            unlocked: [UnlockIds.ActivitiesWork],
            activity: WorkActivity("pixelworks", "software", "intern")));
        Assert.True(page.IsRunningOnThisPage);

        await activity.StopCommand.ExecuteAsync(null);
        Assert.Equal("Shared rejection.", page.StatusText);
    }

    [Fact]
    public async Task EmptyCatalog_ShowsEmptyStateWithoutSelection()
    {
        var (_, _, _, page, disposables) = Create(
            catalog: () => new ActivityCatalogQueryResult([], [], [], []));
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Empty(page.Companies);
        Assert.Empty(page.Careers);
        Assert.Empty(page.Ranks);
        Assert.True(page.IsEmpty);
        Assert.False(page.HasSelection);
        Assert.Null(page.SelectedCompany);
        Assert.Equal("Career ladder", page.Title);
        Assert.False(page.ToggleWorkCommand.CanExecute(null));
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
