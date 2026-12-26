using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class GeneralizedSkillsAndActivitiesTests
{
    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    private static ImmutableDictionary<string, double> Rates(params (string SkillId, double Rate)[] rates) =>
        rates.ToImmutableDictionary(pair => pair.SkillId, pair => pair.Rate, StringComparer.Ordinal);

    private static ImmutableDictionary<AugmentationModifier, double> Effects(
        params (AugmentationModifier Modifier, double Factor)[] effects) =>
        effects.ToImmutableDictionary(effect => effect.Modifier, effect => effect.Factor);

    private static CompanyDefinition FastCompany() => new(
        "test-co",
        "Test Co",
        "A compact company used to test generalized careers.",
        [
            new CompanyCareerDefinition(
                "software",
                "Software",
                [
                    new CompanyRankDefinition(
                        "trainee",
                        "Trainee",
                        10m,
                        10d,
                        Rates((SkillIds.Hacking, 1000d), (SkillIds.Charisma, 1000d)),
                        TestContent.SingleWeight(),
                        0d,
                        0d,
                        ImmutableDictionary<string, int>.Empty),
                    new CompanyRankDefinition(
                        "specialist",
                        "Specialist",
                        20m,
                        20d,
                        Rates((SkillIds.Hacking, 1000d), (SkillIds.Charisma, 1000d)),
                        TestContent.SingleWeight(),
                        0d,
                        0d,
                        ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 2)),
                    new CompanyRankDefinition(
                        "lead",
                        "Lead",
                        30m,
                        30d,
                        Rates((SkillIds.Hacking, 1000d), (SkillIds.Charisma, 1000d)),
                        TestContent.SingleWeight(),
                        0d,
                        5d,
                        ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 4))
                ])
        ]);

    private static GameSetup WithContent(GameContent content, GameSetup? setup = null) =>
        (setup ?? TestSetup.Starter) with { Content = content };

    [Fact]
    public void Advance_CharismaCourse_AwardsCharismaExperienceAndEmitsSkillLevelGained()
    {
        var content = new GameContent
        {
            Facilities =
            [
                new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)
            ],
            Courses =
            [
                new CourseDefinition("charisma-lab", "Charisma Lab", FacilityKind.University, 0m, TestContent.CharismaRates(1000d))
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content));

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var course = Assert.Single(catalog.Courses);
        Assert.Equal(1000d, Assert.Single(course.Offers).ExperiencePerSecond[SkillIds.Charisma]);

        var started = engine.ExecuteCommand(new StartStudyCommand("charisma-lab"), Actor.Terminal);
        Assert.True(started.IsSuccess);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        var expectedLevel = SkillFormulas.CalculateLevel(50d, TestBalance.Default);
        Assert.True(expectedLevel > 1);
        var gained = Assert.IsType<SkillLevelGained>(Assert.Single(publication.Events));
        Assert.Equal(SkillIds.Charisma, gained.Skill);
        Assert.Equal(1, gained.PreviousLevel);
        Assert.Equal(expectedLevel, gained.NewLevel);
        Assert.Equal(50d, publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience, 6);
        Assert.Equal(expectedLevel, publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Level);
        Assert.Equal(0d, publication.View.Player.HackingExperience);
        Assert.Equal(1, publication.View.Player.HackingLevel);
        Assert.NotNull(publication.View.Activity);
        Assert.Equal(50d, publication.View.Activity!.ExperienceGained[SkillIds.Charisma], 6);
        Assert.False(publication.View.Activity.ExperienceGained.ContainsKey(SkillIds.Hacking));
    }

    [Fact]
    public void Advance_CharismaAugmentationModifiers_ApplyToCharismaLevelAndExperience()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    GameContent.TestLabFactionId,
                    "Test Lab",
                    "A test faction.",
                    TestContent.Requirements(),
                    [],
                    [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "charisma-boost",
                    "Charisma Boost",
                    "A test charisma augmentation.",
                    [GameContent.TestLabFactionId],
                    0m,
                    0d,
                    [],
                    Effects(
                        (AugmentationModifier.CharismaSkill, 2d),
                        (AugmentationModifier.CharismaExperience, 2d)))
            ],
            Courses =
            [
                new CourseDefinition("charisma-lab", "Charisma Lab", FacilityKind.University, 0m, TestContent.CharismaRates(1000d))
            ],
            Facilities =
            [
                new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content));
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand("charisma-boost"), Actor.Terminal);
        ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        engine.Commit();

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());
        Assert.Equal(
            2000d,
            Assert.Single(Assert.Single(catalog.Courses).Offers).ExperiencePerSecond[SkillIds.Charisma],
            6);
        var charismaBefore = engine.Current.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma);
        Assert.Equal(2, charismaBefore.Level);

        Assert.True(engine.ExecuteCommand(new StartStudyCommand("charisma-lab"), Actor.Terminal).IsSuccess);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        var expectedLevel = SkillFormulas.CalculateLevel(100d, TestBalance.Default, 2d);
        var charismaAfter = publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma);
        Assert.Equal(100d, charismaAfter.Experience, 6);
        Assert.Equal(expectedLevel, charismaAfter.Level);
        Assert.True(charismaAfter.Level > charismaBefore.Level);
        Assert.Equal(100d, publication.View.Activity!.ExperienceGained[SkillIds.Charisma], 6);
    }

    [Fact]
    public void CompanyWork_ApplyWorkPromoteAndStop_UpdatesEmploymentActivityAndSkills()
    {
        var content = new GameContent { Companies = [FastCompany()] };
        var engine = TestGame.CreateEngine(WithContent(content));

        var initialCatalog = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var initialCompany = Assert.Single(initialCatalog.Companies);
        Assert.False(initialCompany.IsEmployed);
        Assert.Equal(string.Empty, initialCompany.CurrentRankId);
        Assert.Equal(3, initialCompany.Ranks.Length);

        var rejectedUnknown = engine.ExecuteCommand(new ApplyForCompanyCommand("missing"), Actor.Terminal);
        Assert.Equal("company-not-found", rejectedUnknown.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var applied = engine.ExecuteCommand(new ApplyForCompanyCommand("test-co"), Actor.Terminal);
        var appliedPublication = engine.Commit();
        Assert.True(applied.IsSuccess);
        Assert.Equal(new CompanyEmploymentResult("test-co", "software", "trainee"), applied.Value);
        var hired = Assert.IsType<CompanyHired>(Assert.Single(appliedPublication.Events));
        Assert.Equal("test-co", hired.CompanyId);
        Assert.Equal("software", hired.CareerId);
        Assert.Equal("trainee", hired.RankId);
        Assert.Equal(
            "company-already-employed",
            engine.ExecuteCommand(new ApplyForCompanyCommand("test-co"), Actor.Terminal).RejectionCode);

        var invalidMode = engine.ExecuteCommand(
            new StartCompanyWorkCommand("test-co", Mode: (ActivityMode)99),
            Actor.Terminal);
        Assert.Equal("activity-invalid", invalidMode.RejectionCode);

        var started = engine.ExecuteCommand(new StartCompanyWorkCommand("test-co"), Actor.Terminal);
        var startedPublication = engine.Commit();
        Assert.True(started.IsSuccess);
        Assert.Equal(new CompanyWorkStartResult("test-co", "software", "trainee", ActivityMode.Focused), started.Value);
        var startedEvent = Assert.IsType<ActivityStarted>(Assert.Single(startedPublication.Events));
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "trainee"), startedEvent.Target);
        Assert.Equal(ActivityMode.Focused, startedEvent.Mode);
        var initialActivity = startedPublication.View.Activity!;
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "trainee"), initialActivity.Target);
        Assert.Equal(new ActivityLabelView("Test Co", "Software, Trainee"), initialActivity.Label);

        Assert.Equal(
            "activity-already-running",
            engine.ExecuteCommand(new StartCompanyWorkCommand("test-co"), Actor.Terminal).RejectionCode);

        TestGame.RunSteps(engine, 1);
        var firstStep = engine.Commit();
        Assert.Equal(0.5m, firstStep.View.Player.Money);
        Assert.Equal(0.5m, firstStep.View.Activity!.MoneyEarned);
        Assert.Equal(0.5d, firstStep.View.Activity.CompanyReputationGained, 8);
        Assert.Equal(50d, firstStep.View.Player.Skills.Single(skill => skill.Id == SkillIds.Hacking).Experience, 6);
        Assert.Equal(50d, firstStep.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience, 6);
        var firstEvents = firstStep.Events.ToArray();
        Assert.Equal(3, firstEvents.Length);
        Assert.Equal(SkillIds.Hacking, Assert.IsType<SkillLevelGained>(firstEvents[0]).Skill);
        Assert.Equal(SkillIds.Charisma, Assert.IsType<SkillLevelGained>(firstEvents[1]).Skill);
        var firstPromotion = Assert.IsType<CompanyPromoted>(firstEvents[2]);
        Assert.Equal(("test-co", "software", "trainee", "specialist"), (firstPromotion.CompanyId, firstPromotion.CareerId, firstPromotion.PreviousRankId, firstPromotion.NewRankId));
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "specialist"), firstStep.View.Activity!.Target);
        Assert.Equal(new ActivityLabelView("Test Co", "Software, Specialist"), firstStep.View.Activity.Label);

        TestGame.RunSteps(engine, 1);
        var secondStep = engine.Commit();
        Assert.Equal(1.5m, secondStep.View.Player.Money);
        Assert.Equal(3.5d, secondStep.View.Activity!.CompanyReputationGained, 8);
        Assert.Equal(100d, secondStep.View.Activity.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(100d, secondStep.View.Activity.ExperienceGained[SkillIds.Charisma], 6);
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "specialist"), secondStep.View.Activity!.Target);
        Assert.DoesNotContain(secondStep.Events, gameEvent => gameEvent is CompanyPromoted);

        TestGame.RunSteps(engine, 1);
        var thirdStep = engine.Commit();
        Assert.Equal(2.5m, thirdStep.View.Player.Money);
        Assert.Equal(9.5d, thirdStep.View.Activity!.CompanyReputationGained, 8);
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "lead"), thirdStep.View.Activity!.Target);
        Assert.Equal(new ActivityLabelView("Test Co", "Software, Lead"), thirdStep.View.Activity.Label);
        var secondPromotion = Assert.Single(thirdStep.Events.OfType<CompanyPromoted>());
        Assert.Equal(("test-co", "software", "specialist", "lead"), (secondPromotion.CompanyId, secondPromotion.CareerId, secondPromotion.PreviousRankId, secondPromotion.NewRankId));

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var company = Assert.Single(catalog.Companies);
        Assert.True(company.IsEmployed);
        Assert.Equal("lead", company.CurrentRankId);
        Assert.Equal(9.5d, company.Reputation, 8);
        Assert.True(company.Ranks.Single(rank => rank.Id == "lead").IsCurrent);

        var stopped = engine.ExecuteCommand(new StopActivityCommand(), Actor.Terminal);
        var stoppedPublication = engine.Commit();
        Assert.True(stopped.IsSuccess);
        var stopEvent = Assert.IsType<ActivityStopped>(Assert.Single(stoppedPublication.Events));
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "lead"), stopEvent.Target);
        Assert.Null(stoppedPublication.View.Activity);
    }

    [Fact]
    public void Advance_BackgroundCompanyWork_AppliesRewardFactor()
    {
        var content = new GameContent { Companies = [FastCompany()] };
        var engine = TestGame.CreateEngine(WithContent(content));
        ExecuteSuccess(engine, new ApplyForCompanyCommand("test-co"), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new StartCompanyWorkCommand("test-co", Mode: ActivityMode.Background),
            Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(0.4m, publication.View.Player.Money);
        Assert.Equal(0.4d, publication.View.Activity!.CompanyReputationGained, 8);
        Assert.Equal(40d, publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Hacking).Experience, 6);
        Assert.Equal(40d, publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience, 6);
    }

    [Fact]
    public void FactionInvitation_CharismaRequirement_IsMetAfterCharismaLevelGains()
    {
        var content = TestContent.Starter with
        {
            Courses =
            [
                new CourseDefinition("charisma-lab", "Charisma Lab", FacilityKind.University, 0m, TestContent.CharismaRates(10_000d))
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content));
        ExecuteSuccess(engine, new EarnMoneyCommand(100_000m, "test"), Actor.Terminal);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();

        var before = engine.ExecuteCommand(
            new ApplyRuleCommand(EventRules.EvaluateFactionInvitationsId, new MoneyEarned(100_000m, 100_000m, "test", Actor.System)),
            Actor.System);
        Assert.True(before.IsSuccess);
        Assert.False(before.Value);
        Assert.DoesNotContain(
            engine.ExecuteQuery(new GetFactionsQuery()).Factions,
            faction => faction.Id == GameContent.RedlineFactionId && faction.IsInvited);

        ExecuteSuccess(engine, new StartStudyCommand("charisma-lab"), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        engine.Commit();
        ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        engine.Commit();

        var applied = engine.ExecuteCommand(
            new ApplyRuleCommand(EventRules.EvaluateFactionInvitationsId, new MoneyEarned(0m, 100_000m, "test", Actor.System)),
            Actor.System);
        var publication = engine.Commit();

        Assert.True(applied.IsSuccess);
        Assert.True(applied.Value);
        Assert.IsType<RuleApplied>(publication.Events[0]);
        var invited = Assert.IsType<FactionInvited>(publication.Events[1]);
        Assert.Equal(GameContent.RedlineFactionId, invited.FactionId);
        var redline = Assert.Single(
            engine.ExecuteQuery(new GetFactionsQuery()).Factions,
            faction => faction.Id == GameContent.RedlineFactionId);
        Assert.True(redline.IsInvited);
        Assert.Equal("Charisma level 2, $100,000", redline.RequirementsText);
    }

    [Fact]
    public void FactionInvitation_CompanyReputationRequirement_IsMetAfterCompanyWork()
    {
        var content = new GameContent
        {
            Companies = [FastCompany()],
            Factions =
            [
                new FactionDefinition(
                    "company-fans",
                    "Company Fans",
                    "They only invite proven company workers.",
                    TestContent.Requirements(companyId: "test-co", companyReputation: 1d),
                    [],
                    [FactionWorkKind.Hacking])
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content));
        Assert.False(Assert.Single(engine.ExecuteQuery(new GetFactionsQuery()).Factions).IsInvited);

        ExecuteSuccess(engine, new ApplyForCompanyCommand("test-co"), Actor.Terminal);
        ExecuteSuccess(engine, new StartCompanyWorkCommand("test-co"), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 2);
        var publication = engine.Commit();

        var invited = Assert.Single(publication.Events.OfType<FactionInvited>());
        Assert.Equal("company-fans", invited.FactionId);
        Assert.Equal(
            "1 Test Co reputation",
            Assert.Single(engine.ExecuteQuery(new GetFactionsQuery()).Factions).RequirementsText);
        Assert.True(Assert.Single(engine.ExecuteQuery(new GetFactionsQuery()).Factions).IsInvited);
    }

    [Fact]
    public void Crime_RepeatsAndResolvesSuccessAndFailureOutcomesWithMultiSkillExperience()
    {
        var successContent = new GameContent
        {
            Crimes =
            [
                new CrimeDefinition(
                    "test-crime",
                    "Test Crime",
                    "A test crime.",
                    TimeSpan.FromMilliseconds(50),
                    100m,
                    0.000001d,
                    Rates((SkillIds.Hacking, 10d), (SkillIds.Charisma, 5d)),
                    Rates((SkillIds.Hacking, 1d), (SkillIds.Charisma, 1d)))
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(successContent));
        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var crimeView = Assert.Single(catalog.Crimes);
        Assert.Equal(TimeSpan.FromMilliseconds(50), crimeView.Duration);
        Assert.Equal(100m, crimeView.MoneyReward);
        Assert.Equal(5d, crimeView.SuccessExperience[SkillIds.Charisma]);

        Assert.Equal(
            "activity-definition-not-found",
            engine.ExecuteCommand(new StartCrimeCommand("missing"), Actor.Terminal).RejectionCode);
        Assert.Equal(
            "activity-invalid",
            engine.ExecuteCommand(new StartCrimeCommand("test-crime", (ActivityMode)99), Actor.Terminal).RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var started = engine.ExecuteCommand(new StartCrimeCommand("test-crime"), Actor.Terminal);
        var startedPublication = engine.Commit();
        Assert.True(started.IsSuccess);
        Assert.Equal(new CrimeStartResult("test-crime", ActivityMode.Focused), started.Value);
        var startedEvent = Assert.IsType<ActivityStarted>(Assert.Single(startedPublication.Events));
        Assert.Equal(new ActivityTarget.Crime("test-crime"), startedEvent.Target);
        Assert.Equal(ActivityMode.Focused, startedEvent.Mode);
        var startedActivity = startedPublication.View.Activity!;
        Assert.Equal(new ActivityTarget.Crime("test-crime"), startedActivity.Target);
        Assert.Equal(new ActivityLabelView("Test Crime", string.Empty), startedActivity.Label);
        Assert.Equal(
            "activity-already-running",
            engine.ExecuteCommand(new StartCrimeCommand("test-crime"), Actor.Terminal).RejectionCode);

        TestGame.RunSteps(engine, 1);
        var firstCompletion = engine.Commit();
        var completed = Assert.IsType<CrimeCompleted>(Assert.Single(firstCompletion.Events));
        Assert.Equal("test-crime", completed.CrimeId);
        Assert.True(completed.Succeeded);
        Assert.Equal(100m, completed.MoneyAwarded);
        Assert.Equal(10d, completed.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(5d, completed.ExperienceGained[SkillIds.Charisma], 6);
        Assert.Equal(100m, firstCompletion.View.Player.Money);
        Assert.Equal(10d, firstCompletion.View.Player.Skills.Single(skill => skill.Id == SkillIds.Hacking).Experience, 6);
        Assert.Equal(5d, firstCompletion.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience, 6);
        Assert.Equal(TimeSpan.FromMilliseconds(50), firstCompletion.View.Activity!.Elapsed);
        Assert.Equal(100m, firstCompletion.View.Activity.MoneyEarned);
        Assert.Equal(10d, firstCompletion.View.Activity.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(5d, firstCompletion.View.Activity.ExperienceGained[SkillIds.Charisma], 6);

        TestGame.RunSteps(engine, 1);
        var secondCompletion = engine.Commit();
        var secondEvent = Assert.IsType<CrimeCompleted>(secondCompletion.Events.OfType<CrimeCompleted>().Single());
        Assert.True(secondEvent.Succeeded);
        Assert.Equal(200m, secondCompletion.View.Player.Money);
        Assert.Equal(20d, secondCompletion.View.Activity!.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(10d, secondCompletion.View.Activity.ExperienceGained[SkillIds.Charisma], 6);

        var stopped = engine.ExecuteCommand(new StopActivityCommand(), Actor.Terminal);
        var stoppedPublication = engine.Commit();
        Assert.True(stopped.IsSuccess);
        var stoppedEvent = Assert.IsType<ActivityStopped>(Assert.Single(stoppedPublication.Events));
        Assert.Equal(new ActivityTarget.Crime("test-crime"), stoppedEvent.Target);
        Assert.Null(stoppedPublication.View.Activity);

        var failureContent = new GameContent
        {
            Crimes =
            [
                new CrimeDefinition(
                    "failed-crime",
                    "Failed Crime",
                    "Always fails.",
                    TimeSpan.FromMilliseconds(50),
                    100m,
                    1e300d,
                    Rates((SkillIds.Hacking, 10d), (SkillIds.Charisma, 5d)),
                    Rates((SkillIds.Hacking, 1d), (SkillIds.Charisma, 1d)))
            ]
        };
        var failureEngine = TestGame.CreateEngine(WithContent(failureContent));
        ExecuteSuccess(failureEngine, new StartCrimeCommand("failed-crime"), Actor.Terminal);
        failureEngine.Commit();
        TestGame.RunSteps(failureEngine, 1);
        var failurePublication = failureEngine.Commit();
        var failed = Assert.IsType<CrimeCompleted>(Assert.Single(failurePublication.Events));
        Assert.False(failed.Succeeded);
        Assert.Equal(0m, failed.MoneyAwarded);
        Assert.Equal(2.5d, failed.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(1.25d, failed.ExperienceGained[SkillIds.Charisma], 6);
        Assert.Equal(0m, failurePublication.View.Player.Money);
        Assert.Equal(2.5d, failurePublication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Hacking).Experience, 6);
        Assert.Equal(1.25d, failurePublication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience, 6);
    }

    [Fact]
    public void Advance_BackgroundCrime_AppliesRewardFactorToMoneyAndExperience()
    {
        var content = new GameContent
        {
            Crimes =
            [
                new CrimeDefinition(
                    "test-crime",
                    "Test Crime",
                    "A test crime.",
                    TimeSpan.FromMilliseconds(50),
                    100m,
                    0.000001d,
                    Rates((SkillIds.Hacking, 10d), (SkillIds.Charisma, 5d)),
                    Rates((SkillIds.Hacking, 1d), (SkillIds.Charisma, 1d)))
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content));
        ExecuteSuccess(engine, new StartCrimeCommand("test-crime", ActivityMode.Background), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        var completed = Assert.IsType<CrimeCompleted>(Assert.Single(publication.Events));
        Assert.True(completed.Succeeded);
        Assert.Equal(80m, completed.MoneyAwarded);
        Assert.Equal(8d, completed.ExperienceGained[SkillIds.Hacking], 6);
        Assert.Equal(4d, completed.ExperienceGained[SkillIds.Charisma], 6);
        Assert.Equal(80m, publication.View.Player.Money);
    }

    [Fact]
    public void GameSnapshot_CapturesAndRestoresSkillsCompaniesAndCompanyWork()
    {
        var content = new GameContent { Companies = [FastCompany()] };
        var setup = WithContent(content);
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new ApplyForCompanyCommand("test-co"), Actor.Terminal);
        ExecuteSuccess(original, new StartCompanyWorkCommand("test-co"), Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, 2);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(100d, snapshot.Player.Skills[SkillIds.Hacking], 6);
        Assert.Equal(100d, snapshot.Player.Skills[SkillIds.Charisma], 6);
        var savedCompany = Assert.Single(snapshot.Companies.Companies);
        Assert.Equal("test-co", savedCompany.Id);
        Assert.Equal("software", savedCompany.CareerId);
        Assert.Equal(3.5d, savedCompany.Reputation, 8);
        Assert.True(savedCompany.IsEmployed);
        Assert.Equal("specialist", savedCompany.RankId);
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "specialist"), savedActivity.Target);
        Assert.Equal(1.5m, savedActivity.MoneyEarned);
        Assert.Equal(3.5d, savedActivity.CompanyReputationGained, 8);
        Assert.Equal(100d, savedActivity.ExperienceGained![SkillIds.Hacking], 6);
        Assert.Equal(100d, savedActivity.ExperienceGained[SkillIds.Charisma], 6);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.Equal(original.Current.Player, restored.Current.Player);
        Assert.Equal(original.Current.Activity, restored.Current.Activity);
        var restoredCompany = Assert.Single(restored.ExecuteQuery(new GetActivityCatalogQuery()).Companies);
        Assert.True(restoredCompany.IsEmployed);
        Assert.Equal("specialist", restoredCompany.CurrentRankId);
        Assert.Equal(3.5d, restoredCompany.Reputation, 8);

        TestGame.RunSteps(original, 1);
        TestGame.RunSteps(restored, 1);
        var originalPublication = original.Commit();
        var restoredPublication = restored.Commit();

        Assert.Equal(originalPublication.View.Player, restoredPublication.View.Player);
        Assert.Equal(originalPublication.View.Activity, restoredPublication.View.Activity);
        Assert.Equal(new ActivityTarget.CompanyWork("test-co", "software", "lead"), restoredPublication.View.Activity!.Target);
        Assert.Equal(
            originalPublication.Events.OfType<CompanyPromoted>().Single().NewRankId,
            restoredPublication.Events.OfType<CompanyPromoted>().Single().NewRankId);
        Assert.Equal(2.5m, restoredPublication.View.Player.Money);
        Assert.Equal(9.5d, restoredPublication.View.Activity.CompanyReputationGained, 8);
    }

    [Fact]
    public void GameSnapshot_CapturesAndRestoresActiveCrimeDeterministically()
    {
        var setup = TestSetup.Starter with { RandomSeed = 42 };
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new StartCrimeCommand(GameContent.MugCrimeId), Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, 30);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.Equal(new ActivityTarget.Crime(GameContent.MugCrimeId), savedActivity.Target);
        Assert.Equal(TimeSpan.FromMilliseconds(1500), savedActivity.Elapsed);
        Assert.NotNull(savedActivity.ExperienceGained);
        Assert.True(savedActivity.ExperienceGained!.ContainsKey(SkillIds.Hacking));
        Assert.True(savedActivity.ExperienceGained.ContainsKey(SkillIds.Charisma));

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.Equal(original.Current.Player, restored.Current.Player);
        Assert.Equal(original.Current.Activity, restored.Current.Activity);

        TestGame.RunSteps(original, 60);
        TestGame.RunSteps(restored, 60);
        var originalPublication = original.Commit();
        var restoredPublication = restored.Commit();

        Assert.Equal(originalPublication.View.Player, restoredPublication.View.Player);
        Assert.Equal(originalPublication.View.Activity, restoredPublication.View.Activity);
        var originalEvents = originalPublication.Events.OfType<CrimeCompleted>().ToArray();
        var restoredEvents = restoredPublication.Events.OfType<CrimeCompleted>().ToArray();
        Assert.Equal(originalEvents.Length, restoredEvents.Length);
        for (var index = 0; index < originalEvents.Length; index++)
        {
            Assert.Equal(originalEvents[index].Succeeded, restoredEvents[index].Succeeded);
            Assert.Equal(originalEvents[index].MoneyAwarded, restoredEvents[index].MoneyAwarded);
            Assert.Equal(
                originalEvents[index].ExperienceGained[SkillIds.Hacking],
                restoredEvents[index].ExperienceGained[SkillIds.Hacking]);
            Assert.Equal(
                originalEvents[index].ExperienceGained[SkillIds.Charisma],
                restoredEvents[index].ExperienceGained[SkillIds.Charisma]);
        }
    }

    [Fact]
    public void InstallAugmentations_ResetsSkillsEmploymentCompanyReputationAndActivity()
    {
        var content = TestContent.Starter with
        {
            Augmentations =
            [
                new AugmentationDefinition(
                    GameContent.TestAugmentationId,
                    "Test Augmentation",
                    "A basic neural enhancement.",
                    [GameContent.TestLabFactionId],
                    1_000m,
                    0d,
                    [],
                    Effects((AugmentationModifier.HackingSkill, 1.1d)))
            ]
        };
        var engine = TestGame.CreateEngine(WithContent(content) with { RandomSeed = 42 });
        ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(engine, new ApplyForCompanyCommand(GameContent.OmnitechCompanyId), Actor.Terminal);
        ExecuteSuccess(engine, new StartCompanyWorkCommand(GameContent.OmnitechCompanyId), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        engine.Commit();
        var before = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var beforeCompany = Assert.Single(before.Companies);
        Assert.True(beforeCompany.IsEmployed);
        Assert.True(beforeCompany.Reputation > 0d);
        Assert.True(engine.Current.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience > 0d);

        ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Null(publication.View.Activity);
        Assert.Equal(0d, publication.View.Player.HackingExperience);
        Assert.Equal(0d, publication.View.Player.Skills.Single(skill => skill.Id == SkillIds.Charisma).Experience);
        var after = engine.ExecuteQuery(new GetActivityCatalogQuery());
        var afterCompany = Assert.Single(after.Companies);
        Assert.False(afterCompany.IsEmployed);
        Assert.Equal(string.Empty, afterCompany.CurrentRankId);
        Assert.Equal(0d, afterCompany.Reputation);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var savedCompany = Assert.Single(snapshot.Companies.Companies);
        Assert.False(savedCompany.IsEmployed);
        Assert.Equal(0d, savedCompany.Reputation);
    }

    [Theory]
    [InlineData("missing-skills")]
    [InlineData("unknown-skill")]
    [InlineData("missing-charisma")]
    [InlineData("negative-skill-xp")]
    [InlineData("nan-skill-xp")]
    [InlineData("missing-companies")]
    [InlineData("invalid-companies")]
    [InlineData("unknown-company")]
    [InlineData("duplicate-company")]
    [InlineData("missing-company-entry")]
    [InlineData("negative-company-reputation")]
    [InlineData("nan-company-reputation")]
    [InlineData("employed-without-rank")]
    [InlineData("employed-unknown-rank")]
    [InlineData("unemployed-with-rank")]
    [InlineData("company-missing-id")]
    [InlineData("activity-unknown-company")]
    [InlineData("activity-unknown-career")]
    [InlineData("activity-unknown-rank")]
    [InlineData("activity-missing-crime")]
    [InlineData("activity-unknown-crime")]
    [InlineData("activity-missing-experience")]
    [InlineData("activity-unknown-skill")]
    [InlineData("activity-negative-experience")]
    public void GameSnapshot_InvalidGeneralizedSkillCompanyOrActivityState_IsRejected(string caseName)
    {
        var engine = TestGame.CreateEngine();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var validCompany = new SnapshotCompany(GameContent.OmnitechCompanyId, 0d, false, string.Empty, string.Empty);
        var validCrime = new SnapshotActivity(
            new ActivityTarget.Crime(GameContent.MugCrimeId),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(1),
            0m,
            ExperienceGained: ImmutableDictionary<string, double>.Empty);
        var validCompanyActivity = new SnapshotActivity(
            new ActivityTarget.CompanyWork(GameContent.OmnitechCompanyId, "software", "intern"),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(1),
            0m,
            ExperienceGained: ImmutableDictionary<string, double>.Empty);
        var invalid = caseName switch
        {
            "missing-skills" => snapshot with
            {
                Player = snapshot.Player with { Skills = null! }
            },
            "unknown-skill" => snapshot with
            {
                Player = snapshot.Player with
                {
                    Skills = snapshot.Player.Skills.Add("luck", 1d)
                }
            },
            "missing-charisma" => snapshot with
            {
                Player = snapshot.Player with
                {
                    Skills = snapshot.Player.Skills.Remove(SkillIds.Charisma)
                }
            },
            "negative-skill-xp" => snapshot with
            {
                Player = snapshot.Player with
                {
                    Skills = snapshot.Player.Skills.SetItem(SkillIds.Hacking, -1d)
                }
            },
            "nan-skill-xp" => snapshot with
            {
                Player = snapshot.Player with
                {
                    Skills = snapshot.Player.Skills.SetItem(SkillIds.Charisma, double.NaN)
                }
            },
            "missing-companies" => snapshot with { Companies = null! },
            "invalid-companies" => snapshot with { Companies = new SnapshotCompanies(default) },
            "unknown-company" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { Id = "missing" }])
            },
            "duplicate-company" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany, validCompany])
            },
            "missing-company-entry" => snapshot with
            {
                Companies = new SnapshotCompanies([])
            },
            "negative-company-reputation" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { Reputation = -1d }])
            },
            "nan-company-reputation" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { Reputation = double.NaN }])
            },
            "employed-without-rank" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { IsEmployed = true, CareerId = "software", RankId = string.Empty }])
            },
            "employed-unknown-rank" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { IsEmployed = true, CareerId = "software", RankId = "missing" }])
            },
            "unemployed-with-rank" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { RankId = "intern" }])
            },
            "company-missing-id" => snapshot with
            {
                Companies = new SnapshotCompanies([validCompany with { Id = string.Empty }])
            },
            "activity-unknown-company" => snapshot with
            {
                Activity = validCompanyActivity with
                {
                    Target = new ActivityTarget.CompanyWork("missing", "software", "intern")
                }
            },
            "activity-unknown-career" => snapshot with
            {
                Activity = validCompanyActivity with
                {
                    Target = new ActivityTarget.CompanyWork(GameContent.OmnitechCompanyId, "missing", "intern")
                }
            },
            "activity-unknown-rank" => snapshot with
            {
                Activity = validCompanyActivity with
                {
                    Target = new ActivityTarget.CompanyWork(GameContent.OmnitechCompanyId, "software", "missing")
                }
            },
            "activity-missing-crime" => snapshot with
            {
                Activity = validCrime with { Target = new ActivityTarget.Crime(string.Empty) }
            },
            "activity-unknown-crime" => snapshot with
            {
                Activity = validCrime with { Target = new ActivityTarget.Crime("missing") }
            },
            "activity-missing-experience" => snapshot with
            {
                Activity = validCrime with { ExperienceGained = null }
            },
            "activity-unknown-skill" => snapshot with
            {
                Activity = validCrime with
                {
                    ExperienceGained = ImmutableDictionary<string, double>.Empty.Add("luck", 1d)
                }
            },
            "activity-negative-experience" => snapshot with
            {
                Activity = validCrime with
                {
                    ExperienceGained = ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, -1d)
                }
            },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid));
    }

    [Fact]
    public void GameSetup_CompanyCrimeAndRequirementValidation_RejectsInvalidDefinitions()
    {
        var emptyRates = ImmutableDictionary<string, double>.Empty;
        var unknownRates = Rates(("luck", 1d));
        var rank = new CompanyRankDefinition(
            "rank",
            "Rank",
            1m,
            1d,
            TestContent.HackingRates(1d),
            TestContent.SingleWeight(),
            0d,
            0d,
            ImmutableDictionary<string, int>.Empty);
        var career = new CompanyCareerDefinition("software", "Software", [rank]);
        CompanyDefinition Company(params CompanyCareerDefinition[] careers) =>
            new("co", "Co", "Co.", [.. careers]);

        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Courses = [new CourseDefinition("course", "Course", FacilityKind.University, 0m, emptyRates)]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Courses = [new CourseDefinition("course", "Course", FacilityKind.University, 0m, unknownRates)]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies =
            [
                Company(career),
                new CompanyDefinition("CO", "Co 2", "Co.", [career])
            ]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies = [new CompanyDefinition("co", "Co", "Co.", [])]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies =
            [
                Company(new CompanyCareerDefinition("software", "Software", [rank, rank]))
            ]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies =
            [
                Company(new CompanyCareerDefinition("software", "Software", [rank with { ExperiencePerSecond = unknownRates }]))
            ]
        })));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies =
            [
                Company(new CompanyCareerDefinition("software", "Software", [rank with { SalaryPerSecond = -1m }]))
            ]
        })));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Companies =
            [
                Company(new CompanyCareerDefinition("software", "Software", [rank with { ReputationPerSecond = double.NaN }]))
            ]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    "lab",
                    "Lab",
                    "Lab.",
                    TestContent.Requirements(companyId: "missing", companyReputation: 1d),
                    [],
                    [FactionWorkKind.Hacking])
            ]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    "lab",
                    "Lab",
                    "Lab.",
                    new Requirements(ImmutableDictionary<string, int>.Empty.Add("luck", 1)),
                    [],
                    [FactionWorkKind.Hacking])
            ]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    "lab",
                    "Lab",
                    "Lab.",
                    TestContent.Requirements(backdooredServers: ["missing"]),
                    [],
                    [FactionWorkKind.Hacking])
            ]
        })));

        var crime = new CrimeDefinition(
            "crime",
            "Crime",
            "Crime.",
            TimeSpan.FromSeconds(1),
            10m,
            0.5d,
            TestContent.HackingRates(1d),
            TestContent.CharismaRates(1d));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes =
            [
                crime,
                crime with { Id = "CRIME" }
            ]
        })));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes = [crime with { Duration = TimeSpan.Zero }]
        })));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes = [crime with { Difficulty = 0d }]
        })));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes = [crime with { MoneyReward = -1m }]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes = [crime with { Experience = unknownRates }]
        })));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(WithContent(new GameContent
        {
            Crimes = [crime with { SuccessWeights = unknownRates }]
        })));
    }
}




