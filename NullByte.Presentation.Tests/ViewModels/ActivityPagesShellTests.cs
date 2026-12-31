using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class ActivityPagesShellTests
{
    private static ActivityCatalogQueryResult EmptyCatalog() => new([], [], [], []);

    private static (FakeGame Game, EnhancedShellViewModel Shell, ActivityPresenter Activity, List<IDisposable> Disposables)
        Create(params string[] unlocks) =>
        Create(EmptyCatalog(), null, unlocks);

    private static (FakeGame Game, EnhancedShellViewModel Shell, ActivityPresenter Activity, List<IDisposable> Disposables)
        Create(
            ActivityCatalogQueryResult catalog,
            PlayerView? player,
            params string[] unlocks)
    {
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetActivityCatalogQuery => catalog,
                GetDialogueEntriesQuery => new DialogueEntriesQueryResult([]),
                _ => null
            }
        };
        game.Publish(FakeGame.CreateView(
            player: player,
            unlocked: unlocks.ToImmutableArray()));
        var selection = new StubInterfaceSelection(InterfaceKind.Enhanced);
        var session = new GameSession(game);
        var terminal = new TerminalViewModel(
            session,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(session));
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var shell = new EnhancedShellViewModel(
            session,
            terminal,
            activity,
            selection,
            saves: null,
            new ImmediateDispatcher());
        return (game, shell, activity, [shell, terminal, activity, session]);
    }

    private static GameView ViewWith(string[] unlocks, ActivityView? activity = null) =>
        FakeGame.CreateView(unlocked: unlocks.ToImmutableArray(), activity: activity);

    private static ActivityView FocusedStudy() =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused);

    private static ActivityView FocusedTraining() =>
        TestActivity.View(
            new ActivityTarget.Training("strength", "iron-gym"),
            new ActivityLabelView("Strength", "Iron Gym"),
            ActivityMode.Focused);

    private static ActivityView FocusedCompanyWork() =>
        TestActivity.View(
            new ActivityTarget.CompanyWork("pixelworks", "software", "intern"),
            new ActivityLabelView("Pixelworks", "Software, Intern"),
            ActivityMode.Focused);

    [Fact]
    public async Task WorkRailVisibilityAndBlocking_FollowActivitiesWorkUnlockAndCompanyWorkTarget()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesWork);
        try
        {
            Assert.True(shell.IsWorkVisible);
            Assert.True(shell.ShowWorkCommand.CanExecute(null));
            Assert.False(shell.IsStudyVisible);
            Assert.False(shell.ShowStudyCommand.CanExecute(null));

            await shell.ShowWorkCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Work, shell.SelectedPage);
            Assert.True(shell.Work.IsActive);

            game.Publish(ViewWith([UnlockIds.ActivitiesWork], FocusedCompanyWork()));
            Assert.Equal(EnhancedPage.Work, shell.SelectedPage);
            Assert.True(shell.Work.IsActive);
            Assert.True(shell.ShowWorkCommand.CanExecute(null));
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
            Assert.False(shell.ShowBotnetCommand.CanExecute(null));
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));

            game.Publish(ViewWith([UnlockIds.ActivitiesWork]));
            Assert.Equal(EnhancedPage.Work, shell.SelectedPage);
            Assert.True(shell.Work.IsActive);
            Assert.True(shell.ShowBotnetCommand.CanExecute(null));

            game.Publish(ViewWith([]));
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.Work.IsActive);
            Assert.False(shell.IsWorkVisible);
            Assert.False(shell.ShowWorkCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public void RailVisibilityAndCommands_FollowEffectiveUnlocks()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime);
        try
        {
            Assert.True(shell.IsStudyVisible);
            Assert.True(shell.IsTrainingVisible);
            Assert.True(shell.IsCrimeVisible);
            Assert.True(shell.ShowStudyCommand.CanExecute(null));
            Assert.True(shell.ShowTrainingCommand.CanExecute(null));
            Assert.True(shell.ShowCrimeCommand.CanExecute(null));

            game.Publish(ViewWith([UnlockIds.ActivitiesLearn]));

            Assert.True(shell.IsStudyVisible);
            Assert.True(shell.IsTrainingVisible);
            Assert.False(shell.IsCrimeVisible);
            Assert.False(shell.ShowCrimeCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public void RailGroups_VisibilityFollowsVisibleDestinations()
    {
        var (game, shell, _, disposables) = Create();
        try
        {
            Assert.False(shell.IsActivitiesGroupVisible);
            Assert.False(shell.IsProgressionGroupVisible);

            game.Publish(ViewWith([UnlockIds.ActivitiesWork]));
            Assert.True(shell.IsActivitiesGroupVisible);
            Assert.False(shell.IsProgressionGroupVisible);

            game.Publish(ViewWith([UnlockIds.FactionsInspect]));
            Assert.False(shell.IsActivitiesGroupVisible);
            Assert.True(shell.IsProgressionGroupVisible);

            game.Publish(ViewWith([UnlockIds.AugmentationsInspect]));
            Assert.False(shell.IsActivitiesGroupVisible);
            Assert.True(shell.IsProgressionGroupVisible);

            game.Publish(ViewWith([]));
            Assert.False(shell.IsActivitiesGroupVisible);
            Assert.False(shell.IsProgressionGroupVisible);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public void ShellPageHeaders_UseSharedHeaderAndShellBackCommands()
    {
        var (_, shell, _, disposables) = Create();
        try
        {
            Assert.Same(shell.CloseSystemCommand, shell.System.Header.BackCommand);
            Assert.Same(shell.CloseNetworkMapCommand, shell.NetworkMap.Header.BackCommand);
            Assert.Same(shell.Editor.BackCommand, shell.Editor.Header.BackCommand);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public void RailVisibilityAndCommands_WithoutUnlocks_AreHiddenAndDisabled()
    {
        var (_, shell, _, disposables) = Create();
        try
        {
            Assert.False(shell.IsStudyVisible);
            Assert.False(shell.IsTrainingVisible);
            Assert.False(shell.IsCrimeVisible);
            Assert.False(shell.ShowStudyCommand.CanExecute(null));
            Assert.False(shell.ShowTrainingCommand.CanExecute(null));
            Assert.False(shell.ShowCrimeCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task LockLoss_WhileOnStudyPage_NavigatesToWorkspaceAndDeactivatesPage()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn);
        try
        {
            await shell.ShowStudyCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);
            Assert.True(shell.Study.IsActive);

            game.Publish(ViewWith([]));

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.Study.IsActive);
            Assert.True(shell.IsWorkspacePage);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task FocusedStudy_StartingOrRestoringFromStudyPage_StaysOnStudyAndBlocksOtherPages()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn);
        try
        {
            await shell.ShowStudyCommand.ExecuteAsync(null);
            game.Publish(ViewWith([UnlockIds.ActivitiesLearn], FocusedStudy()));

            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);
            Assert.True(shell.Study.IsActive);
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
            Assert.True(shell.ShowStudyCommand.CanExecute(null));
            Assert.False(shell.ShowTrainingCommand.CanExecute(null));
            Assert.False(shell.ShowCrimeCommand.CanExecute(null));
            Assert.False(shell.ShowBotnetCommand.CanExecute(null));
            Assert.False(shell.ShowCloudServersCommand.CanExecute(null));
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));
            Assert.False(shell.ShowSystemCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task TargetChange_WhileBlockingStaysTrue_ReappliesNavigationRule()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn);
        try
        {
            await shell.ShowStudyCommand.ExecuteAsync(null);
            game.Publish(ViewWith([UnlockIds.ActivitiesLearn], FocusedStudy()));
            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);

            game.Publish(ViewWith([UnlockIds.ActivitiesLearn], FocusedTraining()));

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.Study.IsActive);
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
            Assert.True(shell.ShowTrainingCommand.CanExecute(null));
            Assert.False(shell.ShowStudyCommand.CanExecute(null));

            await shell.ShowTrainingCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Training, shell.SelectedPage);
            Assert.True(shell.Training.IsActive);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task StopFocusedStudy_StaysOnStudyPageAndReEnablesNavigation()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn);
        try
        {
            await shell.ShowStudyCommand.ExecuteAsync(null);
            game.Publish(ViewWith([UnlockIds.ActivitiesLearn], FocusedStudy()));
            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);
            Assert.False(shell.ShowBotnetCommand.CanExecute(null));

            game.Publish(ViewWith([UnlockIds.ActivitiesLearn]));

            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);
            Assert.True(shell.Study.IsActive);
            Assert.True(shell.ShowBotnetCommand.CanExecute(null));
            Assert.True(shell.ShowStudyCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task CloseSystem_WhenPreviousPageLosesUnlock_FallsBackToWorkspace()
    {
        var (game, shell, _, disposables) = Create(UnlockIds.ActivitiesLearn);
        try
        {
            await shell.ShowStudyCommand.ExecuteAsync(null);
            await shell.ShowSystemCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.System, shell.SelectedPage);

            game.Publish(ViewWith([]));
            await shell.CloseSystemCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.Study.IsActive);
            Assert.False(shell.IsSystemPage);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task CrimeWeakSpot_TrainingShortcut_OpensTrainingWithSkillSelected()
    {
        var catalog = CrimeCatalog(weightsSkill: "dexterity");
        var (_, shell, _, disposables) = Create(
            catalog,
            CrimePlayer(),
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesCrime);
        try
        {
            await shell.ShowCrimeCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Crime, shell.SelectedPage);
            Assert.True(shell.Crime.IsActive);
            Assert.Equal("Train Dexterity", shell.Crime.WeakSpotActionLabel);

            await shell.Crime.UseWeakSpotCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.Training, shell.SelectedPage);
            Assert.False(shell.Crime.IsActive);
            Assert.True(shell.Training.IsActive);
            Assert.Equal("dexterity", shell.Training.SelectedSkill?.SkillId);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task CrimeWeakSpot_StudyShortcut_OpensStudyPage()
    {
        var catalog = CrimeCatalog(weightsSkill: "hacking");
        var (_, shell, _, disposables) = Create(
            catalog,
            CrimePlayer(),
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesCrime);
        try
        {
            await shell.ShowCrimeCommand.ExecuteAsync(null);
            Assert.Equal("Study Hacking", shell.Crime.WeakSpotActionLabel);

            await shell.Crime.UseWeakSpotCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.Study, shell.SelectedPage);
            Assert.False(shell.Crime.IsActive);
            Assert.True(shell.Study.IsActive);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task CrimeWeakSpot_WhileFocusedCrimeBlocks_DoesNotNavigate()
    {
        var catalog = CrimeCatalog(weightsSkill: "dexterity");
        var (game, shell, _, disposables) = Create(
            catalog,
            CrimePlayer(),
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesCrime);
        try
        {
            await shell.ShowCrimeCommand.ExecuteAsync(null);
            game.Publish(FakeGame.CreateView(
                player: CrimePlayer(),
                unlocked: [UnlockIds.ActivitiesLearn, UnlockIds.ActivitiesCrime],
                activity: TestActivity.View(
                    new ActivityTarget.Crime("alpha"),
                    new ActivityLabelView("Alpha Job", string.Empty),
                    ActivityMode.Focused)));

            Assert.Equal(EnhancedPage.Crime, shell.SelectedPage);
            Assert.True(shell.Crime.HasWeakSpot);
            Assert.False(shell.Crime.UseWeakSpotCommand.CanExecute(null));
            Assert.False(await shell.ShowTrainingForSkillAsync("dexterity"));
            Assert.Equal(EnhancedPage.Crime, shell.SelectedPage);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    private static PlayerView CrimePlayer() =>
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
                new SkillView("dexterity", 15, 30d, 0d, 60d),
                new SkillView("hacking", 14, 500d, 0d, 600d)
            ]);

    private static ActivityCatalogQueryResult CrimeCatalog(string weightsSkill)
    {
        var crime = new CrimeQueryResult(
            "alpha",
            "Alpha Job",
            "A test crime.",
            TimeSpan.FromSeconds(10),
            0.5d,
            1000m,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, double>.Empty.Add(weightsSkill, 1d));
        var courses = new[]
        {
            new CourseQueryResult(
                "dexterity",
                "Dexterity",
                FacilityKind.Gym,
                10m,
                [],
                [
                    new CourseOfferQueryResult(
                        "iron-gym",
                        10m,
                        ImmutableDictionary<string, double>.Empty.Add("dexterity", 1d))
                ]),
            new CourseQueryResult(
                "hacking",
                "Hacking",
                FacilityKind.University,
                10m,
                [],
                [
                    new CourseOfferQueryResult(
                        "rothman-university",
                        10m,
                        ImmutableDictionary<string, double>.Empty.Add("hacking", 2d))
                ])
        };
        return new ActivityCatalogQueryResult(
            [
                new FacilityQueryResult("iron-gym", "Iron Gym", FacilityKind.Gym, 1d, 1m),
                new FacilityQueryResult("rothman-university", "Rothman University", FacilityKind.University, 1d, 1m)
            ],
            courses.ToImmutableArray(),
            [],
            [crime]);
    }

    private static void DisposeAll(IEnumerable<IDisposable> disposables)
    {
        foreach (var disposable in disposables)
            disposable.Dispose();
    }
}
