using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class StudyActivityTests
{
    private static GameEngine CreateStudyEngine(decimal money = 1_000m, GameSetup? setup = null)
    {
        var engine = TestGame.CreateEngine(setup);
        if (money > 0m)
        {
            var earned = engine.ExecuteCommand(new EarnMoneyCommand(money, "test"), Actor.System);
            Assert.True(earned.IsSuccess);
            engine.Commit();
        }

        return engine;
    }

    [Fact]
    public void GetActivityCatalogQuery_StarterContent_ReturnsFacilitiesAndEffectiveFocusedOffers()
    {
        var engine = CreateStudyEngine();

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());

        Assert.Collection(
            catalog.Facilities,
            facility =>
            {
                Assert.Equal("rothman-university", facility.Id);
                Assert.Equal("Rothman University", facility.Name);
                Assert.Equal(1d, facility.ExperienceMultiplier);
                Assert.Equal(1m, facility.CostMultiplier);
            },
            facility =>
            {
                Assert.Equal("summit-university", facility.Id);
                Assert.Equal("Summit University", facility.Name);
                Assert.Equal(2d, facility.ExperienceMultiplier);
                Assert.Equal(3m, facility.CostMultiplier);
            });

        var computerScience = Assert.Single(catalog.Courses, course => course.Id == "computer-science");
        Assert.Equal("Computer Science", computerScience.Name);
        Assert.Equal(0m, computerScience.CostPerSecond);
        Assert.Equal(["rothman-university"], computerScience.AllowedFacilityIds);
        var freeOffer = Assert.Single(computerScience.Offers);
        Assert.Equal("rothman-university", freeOffer.FacilityId);
        Assert.Equal(0m, freeOffer.CostPerSecond);
        Assert.Equal(0.5d, freeOffer.ExperiencePerSecond[SkillIds.Hacking], 6);

        var algorithms = Assert.Single(catalog.Courses, course => course.Id == "algorithms");
        Assert.Equal("Algorithms", algorithms.Name);
        Assert.Equal(40m, algorithms.CostPerSecond);
        Assert.True(algorithms.AllowedFacilityIds.IsDefaultOrEmpty);
        Assert.Collection(
            algorithms.Offers,
            offer =>
            {
                Assert.Equal("rothman-university", offer.FacilityId);
                Assert.Equal(40m, offer.CostPerSecond);
                Assert.Equal(2d, offer.ExperiencePerSecond[SkillIds.Hacking], 6);
            },
            offer =>
            {
                Assert.Equal("summit-university", offer.FacilityId);
                Assert.Equal(120m, offer.CostPerSecond);
                Assert.Equal(4d, offer.ExperiencePerSecond[SkillIds.Hacking], 6);
            });

        var management = Assert.Single(catalog.Courses, course => course.Id == "management");
        Assert.Equal("Management", management.Name);
        Assert.Equal(20m, management.CostPerSecond);
        Assert.Equal(1.5d, management.Offers[0].ExperiencePerSecond[SkillIds.Charisma], 6);
        Assert.False(management.Offers[0].ExperiencePerSecond.ContainsKey(SkillIds.Hacking));
    }

    [Fact]
    public void GetActivityCatalogQuery_BalanceOverrides_ApplyCostAndExperienceMultipliers()
    {
        var setup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with
            {
                ClassCostMultiplier = 2m,
                ClassExperienceMultiplier = 3d
            }
        };
        var engine = CreateStudyEngine(setup: setup);

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());

        var algorithms = Assert.Single(catalog.Courses, course => course.Id == "algorithms");
        Assert.Equal(80m, algorithms.Offers[0].CostPerSecond);
        Assert.Equal(6d, algorithms.Offers[0].ExperiencePerSecond[SkillIds.Hacking], 6);
        Assert.Equal(240m, algorithms.Offers[1].CostPerSecond);
        Assert.Equal(12d, algorithms.Offers[1].ExperiencePerSecond[SkillIds.Hacking], 6);
        var computerScience = Assert.Single(catalog.Courses, course => course.Id == "computer-science");
        Assert.Equal(0m, computerScience.Offers[0].CostPerSecond);
        Assert.Equal(1.5d, computerScience.Offers[0].ExperiencePerSecond[SkillIds.Hacking], 6);
    }

    [Fact]
    public void GetActivityCatalogQuery_EmptyContent_ReturnsEmptyCatalog()
    {
        var engine = CreateStudyEngine(setup: TestSetup.Starter with { Content = new GameContent() });

        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());

        Assert.Empty(catalog.Facilities);
        Assert.Empty(catalog.Courses);
    }

    [Fact]
    public void StartStudyCommand_ValidCourseWithOmittedFacility_StartsAtCheapestFacility()
    {
        var engine = CreateStudyEngine();

        var result = engine.ExecuteCommand(new StartStudyCommand("ALGORITHMS"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(new StudyStartResult("algorithms", "rothman-university", ActivityMode.Focused), result.Value);
        var started = Assert.IsType<ActivityStarted>(Assert.Single(publication.Events));
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), started.Target);
        Assert.Equal(ActivityMode.Focused, started.Mode);
        Assert.NotNull(publication.View.Activity);
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), publication.View.Activity.Target);
        Assert.Equal(
            new ActivityLabelView("Algorithms", "Rothman University"),
            publication.View.Activity.Label);
        Assert.Equal(ActivityMode.Focused, publication.View.Activity.Mode);
        Assert.Equal(TimeSpan.Zero, publication.View.Activity.Elapsed);
        Assert.Equal(0m, publication.View.Activity.MoneySpent);
        Assert.Equal(0d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"));
        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.Equal(0d, publication.View.Player.HackingExperience);
    }

    [Fact]
    public void StartStudyCommand_SelectedFacility_NormalizesCanonicalIds()
    {
        var engine = CreateStudyEngine();

        var result = engine.ExecuteCommand(
            new StartStudyCommand("ALGORITHMS", "SUMMIT-UNIVERSITY", ActivityMode.Background),
            Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal(new StudyStartResult("algorithms", "summit-university", ActivityMode.Background), result.Value);
    }

    [Fact]
    public void StartStudyCommand_Rejections_DoNotMutateOrEmitEvents()
    {
        var engine = CreateStudyEngine(money: 10m);

        var unknownCourse = engine.ExecuteCommand(new StartStudyCommand("missing"), Actor.Terminal);
        var unknownFacility = engine.ExecuteCommand(new StartStudyCommand("algorithms", "missing"), Actor.Terminal);
        var disallowed = engine.ExecuteCommand(
            new StartStudyCommand("computer-science", "summit-university"),
            Actor.Terminal);
        var invalidMode = engine.ExecuteCommand(
            new StartStudyCommand("computer-science", Mode: (ActivityMode)99),
            Actor.Terminal);
        var insufficient = engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal);

        Assert.Equal("activity-definition-not-found", unknownCourse.RejectionCode);
        Assert.Equal("activity-definition-not-found", unknownFacility.RejectionCode);
        Assert.Equal("activity-definition-not-found", disallowed.RejectionCode);
        Assert.Equal("activity-invalid", invalidMode.RejectionCode);
        Assert.Equal("insufficient-funds", insufficient.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Null(publication.View.Activity);
        Assert.Equal(10m, publication.View.Player.Money);
    }

    [Fact]
    public void StartStudyCommand_ExactOneSecondCost_IsAllowed()
    {
        var engine = CreateStudyEngine(money: 40m);

        var result = engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal);

        Assert.True(result.IsSuccess);
        Assert.Equal(40m, engine.Current.Player.Money);
    }

    [Fact]
    public void StartStudyCommand_WhileActivityActive_IsRejectedWithoutMutation()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("computer-science"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var result = engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("activity-already-running", result.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void Advance_FocusedPaidStudy_DeductsCostAndAwardsExperience()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(998m, publication.View.Player.Money);
        Assert.Equal(0.1d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(TimeSpan.FromMilliseconds(50), publication.View.Activity!.Elapsed);
        Assert.Equal(2m, publication.View.Activity.MoneySpent);
        Assert.Equal(0.1d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
        Assert.Empty(publication.Events);
    }

    [Fact]
    public void Advance_FreeStudy_ChargesNothingAndAwardsCourseRate()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("computer-science"), Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.Equal(0.025d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(0m, publication.View.Activity!.MoneySpent);
        Assert.Equal(0.025d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
    }

    [Fact]
    public void Advance_FreeStudyAtPremiumFacility_DoesNotApplyFacilityExperienceMultiplier()
    {
        var content = new GameContent
        {
            Facilities =
            [
                new FacilityDefinition("free-university", "Free University", FacilityKind.University, 2d, 1m)
            ],
            Courses =
            [
                new CourseDefinition("free-course", "Free Course", FacilityKind.University, 0m, TestContent.HackingRates(1d))
            ]
        };
        var engine = CreateStudyEngine(setup: TestSetup.Starter with { Content = content });
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("free-course"), Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(0.05d, publication.View.Activity!.ExperienceGained.GetValueOrDefault("hacking"), 6);
    }

    [Fact]
    public void Advance_AlgorithmsAtSummit_UsesFacilityMultipliers()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(
            new StartStudyCommand("algorithms", "summit-university"),
            Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(994m, publication.View.Player.Money);
        Assert.Equal(0.2d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(6m, publication.View.Activity!.MoneySpent);
        Assert.Equal(0.2d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
    }

    [Fact]
    public void Advance_BackgroundStudy_AwardsReducedExperienceButChargesFullTuition()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(
            new StartStudyCommand("algorithms", Mode: ActivityMode.Background),
            Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(998m, publication.View.Player.Money);
        Assert.Equal(0.08d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(0.08d, publication.View.Activity!.ExperienceGained.GetValueOrDefault("hacking"), 6);
        Assert.Equal(2m, publication.View.Activity.MoneySpent);
    }

    [Fact]
    public void Advance_CustomBalanceMultipliers_ApplyToAdvancement()
    {
        var setup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with
            {
                UnfocusedRewardFactor = 0.5d,
                ClassCostMultiplier = 2.5m,
                ClassExperienceMultiplier = 3d
            }
        };
        var engine = CreateStudyEngine(setup: setup);
        Assert.True(engine.ExecuteCommand(
            new StartStudyCommand("algorithms", Mode: ActivityMode.Background),
            Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(995m, publication.View.Player.Money);
        Assert.Equal(0.15d, publication.View.Player.HackingExperience, 6);
    }

    [Fact]
    public void Advance_InsufficientFundsForStep_StopsWithoutChargingOrAwardingThatStep()
    {
        var engine = CreateStudyEngine(money: 40m);
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 20);
        var afterSpending = engine.Commit();
        Assert.Equal(0m, afterSpending.View.Player.Money);
        Assert.Equal(2d, afterSpending.View.Player.HackingExperience, 6);
        Assert.Equal(TimeSpan.FromSeconds(1), afterSpending.View.Activity!.Elapsed);
        Assert.NotNull(afterSpending.View.Activity);

        TestGame.RunSteps(engine, 1);
        var stopped = engine.Commit();

        var stopEvent = Assert.IsType<ActivityStopped>(Assert.Single(stopped.Events));
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), stopEvent.Target);
        Assert.Equal(ActivityStopReason.InsufficientFunds, stopEvent.Reason);
        Assert.Null(stopped.View.Activity);
        Assert.Equal(0m, stopped.View.Player.Money);
        Assert.Equal(2d, stopped.View.Player.HackingExperience, 6);

        TestGame.RunSteps(engine, 1);
        var idle = engine.Commit();
        Assert.Empty(idle.Events);
        Assert.Null(idle.View.Activity);
        Assert.Equal(2d, idle.View.Player.HackingExperience, 6);
    }

    [Fact]
    public void Advance_LevelThresholdCrossed_EmitsSkillLevelGainedWithFinalLevel()
    {
        var threshold = HackingFormulas.CalculateExperienceForLevel(2, TestBalance.Default);
        var setup = TestSetup.Starter with { StartingHackingExperience = threshold - 0.001d };
        var engine = CreateStudyEngine(setup: setup);
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("computer-science"), Actor.Terminal).IsSuccess);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        var levelEvent = Assert.IsType<SkillLevelGained>(Assert.Single(publication.Events));
        Assert.Equal("hacking", levelEvent.Skill);
        Assert.Equal(1, levelEvent.PreviousLevel);
        Assert.Equal(2, levelEvent.NewLevel);
        Assert.Equal(2, publication.View.Player.HackingLevel);
    }

    [Fact]
    public void Advance_MultipleStepsInOneAdvance_AccumulatesProgressAndOrdersEvents()
    {
        var threshold = HackingFormulas.CalculateExperienceForLevel(2, TestBalance.Default);
        var setup = TestSetup.Starter with { StartingHackingExperience = threshold - 0.01d };
        var engine = CreateStudyEngine(setup: setup);
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var steps = engine.Advance(TimeSpan.FromMilliseconds(150));
        var publication = engine.Commit();

        Assert.Equal(3, steps);
        Assert.Equal(994m, publication.View.Player.Money);
        Assert.Equal(TimeSpan.FromMilliseconds(150), publication.View.Activity!.Elapsed);
        Assert.Equal(6m, publication.View.Activity.MoneySpent);
        Assert.Equal(0.3d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
        var levelEvent = Assert.IsType<SkillLevelGained>(Assert.Single(publication.Events));
        Assert.Equal(2, levelEvent.NewLevel);
    }

    [Fact]
    public void Advance_Paused_DoesNotProgressActivity()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        Assert.True(engine.ExecuteCommand(new SetPausedCommand(true), Actor.Terminal).IsSuccess);
        engine.Commit();

        var steps = engine.Advance(TimeSpan.FromSeconds(1));
        var publication = engine.Commit();

        Assert.Equal(0, steps);
        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.Equal(TimeSpan.Zero, publication.View.Activity!.Elapsed);
        Assert.Empty(publication.Events);
    }

    [Fact]
    public void Advance_SpeedMultiplier_AdvancesScaledFixedSteps()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        Assert.True(engine.ExecuteCommand(new SetSimulationSpeedCommand(2), Actor.Terminal).IsSuccess);
        engine.Commit();

        var steps = engine.Advance(TimeSpan.FromMilliseconds(100));
        var publication = engine.Commit();

        Assert.Equal(4, steps);
        Assert.Equal(992m, publication.View.Player.Money);
        Assert.Equal(0.4d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(TimeSpan.FromMilliseconds(200), publication.View.Activity!.Elapsed);
    }

    [Fact]
    public void StopActivityCommand_ActiveActivity_ClearsViewAndEmitsStopped()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var result = engine.ExecuteCommand(new StopActivityCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        var stopped = Assert.IsType<ActivityStopped>(Assert.Single(publication.Events));
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), stopped.Target);
        Assert.Equal(ActivityStopReason.Stopped, stopped.Reason);
        Assert.Null(publication.View.Activity);
    }

    [Fact]
    public void StopActivityCommand_NoActiveActivity_IsRejectedWithoutEvents()
    {
        var engine = CreateStudyEngine();

        var result = engine.ExecuteCommand(new StopActivityCommand(), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("no-active-activity", result.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void SetActivityModeCommand_SwitchesModeWithoutChangingProgressOrEmittingEvents()
    {
        var engine = CreateStudyEngine();
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        engine.Commit();

        var same = engine.ExecuteCommand(new SetActivityModeCommand(ActivityMode.Focused), Actor.Ui);
        var switched = engine.ExecuteCommand(new SetActivityModeCommand(ActivityMode.Background), Actor.Ui);
        var switchedPublication = engine.Commit();
        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.True(same.IsSuccess);
        Assert.True(switched.IsSuccess);
        Assert.Empty(switchedPublication.Events);
        Assert.Equal(ActivityMode.Background, switchedPublication.View.Activity!.Mode);
        Assert.Equal(TimeSpan.FromMilliseconds(50), switchedPublication.View.Activity.Elapsed);
        Assert.Equal(2m, switchedPublication.View.Activity.MoneySpent);
        Assert.Equal(0.1d, switchedPublication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
        Assert.Equal(996m, publication.View.Player.Money);
        Assert.Equal(0.18d, publication.View.Player.HackingExperience, 6);
        Assert.Equal(TimeSpan.FromMilliseconds(100), publication.View.Activity!.Elapsed);
        Assert.Equal(4m, publication.View.Activity.MoneySpent);
        Assert.Equal(0.18d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
    }

    [Fact]
    public void SetActivityModeCommand_InvalidOrIdle_IsRejectedWithoutMutation()
    {
        var engine = CreateStudyEngine();

        var idle = engine.ExecuteCommand(new SetActivityModeCommand(ActivityMode.Background), Actor.Ui);
        var invalidMode = engine.ExecuteCommand(
            new SetActivityModeCommand((ActivityMode)99),
            Actor.Ui);

        Assert.Equal("no-active-activity", idle.RejectionCode);
        Assert.Equal("activity-mode-invalid", invalidMode.RejectionCode);
        Assert.True(engine.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var invalidWhileActive = engine.ExecuteCommand(
            new SetActivityModeCommand((ActivityMode)99),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("activity-mode-invalid", invalidWhileActive.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(ActivityMode.Focused, publication.View.Activity!.Mode);
    }

    [Fact]
    public void GameSnapshot_CapturesAndRestoresActiveStudyExactlyAndContinues()
    {
        var setup = TestSetup.Starter;
        var original = CreateStudyEngine(setup: setup);
        Assert.True(original.ExecuteCommand(new StartStudyCommand("algorithms"), Actor.Terminal).IsSuccess);
        Assert.True(original.ExecuteCommand(new SetActivityModeCommand(ActivityMode.Background), Actor.Terminal).IsSuccess);
        original.Commit();
        TestGame.RunSteps(original, 3);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(14, snapshot.Version);
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), savedActivity.Target);
        Assert.Equal(ActivityMode.Background, savedActivity.Mode);
        Assert.Equal(TimeSpan.FromMilliseconds(150), savedActivity.Elapsed);
        Assert.Equal(6m, savedActivity.MoneySpent);
        Assert.Equal(0.24d, savedActivity.ExperienceGained!.GetValueOrDefault("hacking"), 6);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.Equal(original.Current.Activity, restored.Current.Activity);
        Assert.Equal(original.Current.Player, restored.Current.Player);

        TestGame.RunSteps(original, 1);
        TestGame.RunSteps(restored, 1);
        var originalPublication = original.Commit();
        var restoredPublication = restored.Commit();

        Assert.Equal(ActivityMode.Background, restoredPublication.View.Activity!.Mode);
        Assert.Equal(originalPublication.View.Activity, restoredPublication.View.Activity);
        Assert.Equal(originalPublication.View.Player, restoredPublication.View.Player);
        Assert.Equal(8m, restoredPublication.View.Activity!.MoneySpent);
        Assert.Equal(0.32d, restoredPublication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 6);
    }

    [Fact]
    public void GameSnapshot_IdleGame_CapturesNullActivity()
    {
        var engine = CreateStudyEngine();
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var restored = TestGame.CreateRestoredEngine(snapshot);

        Assert.Null(snapshot.Activity);
        Assert.Null(restored.Current.Activity);
    }

    [Theory]
    [InlineData("missing-course")]
    [InlineData("disallowed-facility")]
    [InlineData("unknown-facility")]
    [InlineData("missing-target")]
    [InlineData("invalid-mode")]
    [InlineData("negative-elapsed")]
    [InlineData("negative-spent")]
    [InlineData("negative-xp")]
    [InlineData("nan-xp")]
    public void GameSnapshot_InvalidActivity_IsRejected(string caseName)
    {
        var engine = CreateStudyEngine();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var valid = new SnapshotActivity(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            ActivityMode.Focused,
            TimeSpan.FromSeconds(1),
            0m,
            ExperienceGained: ImmutableDictionary<string, double>.Empty);
        var invalid = caseName switch
        {
            "missing-course" => valid with { Target = new ActivityTarget.Study("missing", "rothman-university") },
            "disallowed-facility" => valid with
            {
                Target = new ActivityTarget.Study("computer-science", "summit-university")
            },
            "unknown-facility" => valid with
            {
                Target = new ActivityTarget.Study("algorithms", "missing")
            },
            "missing-target" => valid with { Target = null },
            "invalid-mode" => valid with { Mode = (ActivityMode)99 },
            "negative-elapsed" => valid with { Elapsed = TimeSpan.FromTicks(-1) },
            "negative-spent" => valid with { MoneySpent = -1m },
            "negative-xp" => valid with { ExperienceGained = ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, -1d) },
            "nan-xp" => valid with { ExperienceGained = ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, double.NaN) },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        Assert.Throws<ArgumentException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Activity = invalid }));
    }

    [Fact]
    public void GameSnapshot_VersionTwo_IsRejectedAsUnsupported()
    {
        var engine = CreateStudyEngine();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 2 }));
    }

    [Fact]
    public void ActivityView_Equality_IncludesResolvedLabel()
    {
        var view = new ActivityView(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused,
            TimeSpan.Zero,
            0m,
            0m,
            0d,
            0d,
            ImmutableDictionary<string, double>.Empty);
        var same = view with { Label = new ActivityLabelView("Algorithms", "Rothman University") };
        var different = view with { Label = new ActivityLabelView("Other", "Rothman University") };

        Assert.Equal(view, same);
        Assert.NotEqual(view, different);
    }

    [Fact]
    public void GameSetup_StudyContentValidation_RejectsInvalidDefinitions()
    {
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities =
                [
                    new FacilityDefinition("school", "A", FacilityKind.University, 1d, 1m),
                    new FacilityDefinition("SCHOOL", "B", FacilityKind.University, 1d, 1m)
                ]
            }
        }));

        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities = [new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)],
                Courses = [new CourseDefinition("course", "Course", FacilityKind.University, 0m, TestContent.HackingRates(1d), ["missing"])]
            }
        }));

        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities = [new FacilityDefinition("school", "School", FacilityKind.University, 0d, 1m)]
            }
        }));

        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities = [new FacilityDefinition("school", "School", FacilityKind.University, 1d, 0m)]
            }
        }));

        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities = [new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)],
                Courses = [new CourseDefinition("course", "Course", FacilityKind.University, -1m, TestContent.HackingRates(1d))]
            }
        }));

        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Facilities = [new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)],
                Courses = [new CourseDefinition("course", "Course", FacilityKind.University, 0m, TestContent.HackingRates(double.NaN))]
            }
        }));
    }
}

