using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.Collections.Immutable;
using System.IO;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedStatsViewModelTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Views_UpdateMoneyServersSkillsAndExposeSharedActivityPresenter()
    {
        var game = new FakeGame();
        var skills = ImmutableArray.Create(
            new SkillView(SkillIds.Hacking, 3, 12.5d, 10d, 20d),
            new SkillView(SkillIds.Strength, 2, 4d, 0d, 8d),
            new SkillView(SkillIds.Defense, 1, 5d, 0d, 10d),
            new SkillView(SkillIds.Dexterity, 4, 15d, 10d, 20d),
            new SkillView(SkillIds.Agility, 1, 0d, 0d, 5d),
            new SkillView(SkillIds.Charisma, 1, 2d, 0d, 4d));
        var player = new PlayerView(
            1234.5m,
            "n00dles",
            "home",
            "scripts",
            3,
            12.5d,
            10d,
            20d,
            3,
            skills);
        var activity = TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Background,
            TimeSpan.FromSeconds(65),
            moneySpent: 12.5m,
            experienceGained: ImmutableDictionary<string, double>
                .Empty.Add("hacking", 3.25d));
        game.Publish(FakeGame.CreateView(player: player, activity: activity));
        var dispatcher = new ImmediateDispatcher();
        using var activityPresenter = new ActivityPresenter(game, dispatcher);
        using var viewModel = new EnhancedStatsViewModel(game, activityPresenter, dispatcher);

        Assert.Equal("$1,234.50", viewModel.MoneyDisplay);
        Assert.Equal(3, viewModel.ServerCount);
        Assert.Equal(SkillIds.All, viewModel.Skills.Select(skill => skill.Id));
        var hacking = viewModel.Skills[0];
        Assert.Equal("Hacking", hacking.DisplayName);
        Assert.Equal(3, hacking.Level);
        Assert.Equal(12.5d, hacking.Experience);
        Assert.Equal(0.25d, hacking.Progress, 6);
        Assert.Equal("Level 3 · 12.5 XP", hacking.LevelDisplay);
        Assert.Equal("25% to level 4 · 7.5 XP remaining", hacking.ProgressDescription);
        var strength = viewModel.Skills[1];
        Assert.Equal(0.5d, strength.Progress, 6);
        Assert.Equal("Level 2 · 4.0 XP", strength.LevelDisplay);
        Assert.Equal("50% to level 3 · 4.0 XP remaining", strength.ProgressDescription);
        Assert.Equal(0d, viewModel.Skills[4].Progress);
        Assert.Equal("0% to level 2 · 5.0 XP remaining", viewModel.Skills[4].ProgressDescription);
        Assert.Same(activityPresenter, viewModel.Activity);
        Assert.True(viewModel.Activity.HasActivity);
        Assert.True(viewModel.Activity.IsBackground);
        Assert.Equal("BACKGROUND · STUDY", viewModel.Activity.Heading);
        Assert.Equal("Algorithms at Rothman University", viewModel.Activity.ActivityLabel);
        Assert.Equal("01:05 elapsed · $12.50 tuition · 3.25 Hacking XP", viewModel.Activity.Details);
        Assert.True(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.True(viewModel.Activity.StopCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(
            player: player with
            {
                Skills = skills.SetItem(1, new SkillView(SkillIds.Strength, 2, 6d, 4d, 12d))
            },
            activity: activity with { Mode = ActivityMode.Focused }));
        Assert.False(viewModel.Activity.IsBackground);
        Assert.Equal("FOCUSED · STUDY", viewModel.Activity.Heading);
        Assert.False(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.True(viewModel.Activity.StopCommand.CanExecute(null));
        Assert.Same(strength, viewModel.Skills[1]);
        Assert.Equal(6d, strength.Experience);
        Assert.Equal(0.25d, strength.Progress, 6);
        Assert.Equal("Level 2 · 6.0 XP", strength.LevelDisplay);
        Assert.Equal("25% to level 3 · 6.0 XP remaining", strength.ProgressDescription);

        game.Publish(FakeGame.CreateView(player: player));
        Assert.False(viewModel.Activity.HasActivity);
        Assert.False(viewModel.Activity.FocusCommand.CanExecute(null));
        Assert.False(viewModel.Activity.StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task QuickSave_SavesToDefaultSlotThroughSaveServiceAndReportsStatus()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0 },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromSeconds(1),
                MaxStepsPerIteration = 1,
                MaxBatchSize = 32
            },
            time,
            TaskPoolScheduler.Default);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(
            directory.Path,
            _ => throw new NotSupportedException("Load is not used by quick-save tests."));
        using var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        using var viewModel = new EnhancedStatsViewModel(session, activity, new ImmediateDispatcher(), saves);

        await viewModel.QuickSaveCommand.ExecuteAsync(null);

        Assert.Equal("Quick saved.", viewModel.QuickSaveStatus);
        Assert.True(File.Exists(Path.Combine(directory.Path, "default.json")));
        Assert.False(viewModel.IsQuickSaving);
    }
}
