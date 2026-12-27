using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class ActivityCommandsTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecuteAsync_StudyWithoutArguments_ListsStarterCatalogAndOffers()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var entries = await host.Terminal.ExecuteAsync("study", TestCancellation);

        Assert.Equal(
            [
                "Study courses:",
                "Computer Science (computer-science)",
                "  Rothman University (rothman-university): free, 0.5 Hacking XP/s",
                "Algorithms (algorithms)",
                "  Rothman University (rothman-university): $40.00/s, 2 Hacking XP/s",
                "  Summit University (summit-university): $120.00/s, 4 Hacking XP/s",
                "Management (management)",
                "  Rothman University (rothman-university): $40.00/s, 1 Charisma XP/s",
                "  Summit University (summit-university): $120.00/s, 2 Charisma XP/s",
                "Leadership (leadership)",
                "  Rothman University (rothman-university): $80.00/s, 2 Charisma XP/s",
                "  Summit University (summit-university): $240.00/s, 4 Charisma XP/s"
            ],
            entries.Select(entry => entry.Text));
    }

    [Fact]
    public async Task ExecuteAsync_StudyWithInvalidArguments_ReturnsUsageAndLookupErrors()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var tooMany = await host.Terminal.ExecuteAsync("study one two three", TestCancellation);
        var unknownCourse = await host.Terminal.ExecuteAsync("study missing", TestCancellation);
        var unknownFacility = await host.Terminal.ExecuteAsync("study algorithms missing", TestCancellation);
        var notOffered = await host.Terminal.ExecuteAsync(
            "study computer-science summit-university",
            TestCancellation);
        var focusUsage = await host.Terminal.ExecuteAsync("focus extra", TestCancellation);
        var stopUsage = await host.Terminal.ExecuteAsync("stop extra", TestCancellation);
        var activityUsage = await host.Terminal.ExecuteAsync("activity extra", TestCancellation);

        Assert.Equal("Usage: study [course] [facility]", Assert.Single(tooMany).Text);
        Assert.Equal("Unknown course: 'missing'.", Assert.Single(unknownCourse).Text);
        Assert.Equal("Unknown facility: 'missing'.", Assert.Single(unknownFacility).Text);
        Assert.Equal("'computer-science' is not offered at 'summit-university'.", Assert.Single(notOffered).Text);
        Assert.Equal("Usage: focus", Assert.Single(focusUsage).Text);
        Assert.Equal("Usage: stop", Assert.Single(stopUsage).Text);
        Assert.Equal("Usage: activity", Assert.Single(activityUsage).Text);
        Assert.All(tooMany.Concat(unknownCourse).Concat(unknownFacility).Concat(notOffered)
            .Concat(focusUsage).Concat(stopUsage).Concat(activityUsage),
            entry => Assert.Equal(TerminalEntryKind.Error, entry.Kind));
    }

    [Fact]
    public async Task ExecuteAsync_StudyStartActivityAndStop_UpdatesViewAndReportsStatus()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);
        Assert.True((await host.Game.SendAsync(
            new EarnMoneyCommand(100m, "test"),
            NullByte.Core.Contracts.Actor.System,
            TestCancellation)).IsSuccess);

        var started = await host.Terminal.ExecuteAsync("study algorithms", TestCancellation);
        var activity = await host.Terminal.ExecuteAsync("activity", TestCancellation);

        Assert.Equal("Started studying Algorithms at Rothman University.", Assert.Single(started).Text);
        Assert.Equal(new ActivityTarget.Study("algorithms", "rothman-university"), host.Game.Current.Activity!.Target);
        Assert.Equal(ActivityMode.Focused, host.Game.Current.Activity.Mode);
        Assert.Equal("Active study: Algorithms at Rothman University", activity[0].Text);
        Assert.Equal("Mode: Focused", activity[1].Text);
        Assert.StartsWith("Elapsed: 00:00 | Tuition: $0.00 | 0 XP", activity[2].Text);

        var stopped = await host.Terminal.ExecuteAsync("stop", TestCancellation);
        var stopAgain = await host.Terminal.ExecuteAsync("stop", TestCancellation);
        var idle = await host.Terminal.ExecuteAsync("activity", TestCancellation);

        Assert.Equal("Activity stopped.", Assert.Single(stopped).Text);
        Assert.Null(host.Game.Current.Activity);
        Assert.Equal("No activity is active.", Assert.Single(stopAgain).Text);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(stopAgain).Kind);
        var idleEntry = Assert.Single(idle);
        Assert.Equal("No active activity.", idleEntry.Text);
        Assert.Equal(TerminalEntryKind.System, idleEntry.Kind);
    }

    [Fact]
    public async Task ExecuteAsync_StudyMatchesDisplayNamesAndStartsFocused()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var entries = await host.Terminal.ExecuteAsync(
            "study \"Computer Science\" \"Rothman University\"",
            TestCancellation);

        Assert.Equal("Started studying Computer Science at Rothman University.", Assert.Single(entries).Text);
        Assert.Equal(ActivityMode.Focused, host.Game.Current.Activity!.Mode);
        Assert.Equal(new ActivityTarget.Study("computer-science", "rothman-university"), host.Game.Current.Activity!.Target);
    }

    [Fact]
    public async Task ExecuteAsync_Company_ListApplyWorkActivityAndStop()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var list = await host.Terminal.ExecuteAsync("company", TestCancellation);
        var usage = await host.Terminal.ExecuteAsync("company unknown", TestCancellation);
        var unknown = await host.Terminal.ExecuteAsync("company apply missing", TestCancellation);
        var careerRequired = await host.Terminal.ExecuteAsync("company apply pixelworks", TestCancellation);
        var applied = await host.Terminal.ExecuteAsync("company apply pixelworks software", TestCancellation);
        var alreadyEmployed = await host.Terminal.ExecuteAsync("company apply pixelworks software", TestCancellation);
        var started = await host.Terminal.ExecuteAsync("company work pixelworks software", TestCancellation);
        var activity = await host.Terminal.ExecuteAsync("activity", TestCancellation);

        Assert.Contains(list, entry => entry.Text.StartsWith("Pixelworks (pixelworks)", StringComparison.Ordinal));
        Assert.Contains(list, entry => entry.Text.Contains("Software Intern (software-intern): $4.00/s", StringComparison.Ordinal));
        Assert.Equal("Usage: company [apply|work] <company> [career]", Assert.Single(usage).Text);
        Assert.Equal("Unknown company: 'missing'.", Assert.Single(unknown).Text);
        Assert.Equal("Choose a career at Pixelworks.", Assert.Single(careerRequired).Text);
        Assert.Equal("Applied to Pixelworks. Career: Software, position: Software Intern.", Assert.Single(applied).Text);
        Assert.Equal("You already work for Pixelworks.", Assert.Single(alreadyEmployed).Text);
        Assert.Equal("Started working at Pixelworks as Software, Software Intern.", Assert.Single(started).Text);
        Assert.NotNull(host.Game.Current.Activity);
        Assert.Equal(
            new ActivityTarget.CompanyWork("pixelworks", "software", "software-intern"),
            host.Game.Current.Activity!.Target);
        Assert.Equal("Active company work: Software, Software Intern at Pixelworks", activity[0].Text);
        Assert.Equal("Mode: Focused", activity[1].Text);
        Assert.StartsWith("Elapsed: 00:00 | Earned: $0.00 | Company reputation: 0 | 0 XP", activity[2].Text);

        host.Time.Advance(TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        var progressed = await host.Terminal.ExecuteAsync("activity", TestCancellation);
        Assert.StartsWith("Elapsed: 00:00 | Earned: $0.20", progressed[2].Text);

        var stopped = await host.Terminal.ExecuteAsync("stop", TestCancellation);
        Assert.Equal("Activity stopped.", Assert.Single(stopped).Text);
        Assert.Null(host.Game.Current.Activity);
    }

    [Fact]
    public async Task ExecuteAsync_Crime_ListStartActivityAndStop()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var list = await host.Terminal.ExecuteAsync("crime", TestCancellation);
        var usage = await host.Terminal.ExecuteAsync("crime mug extra", TestCancellation);
        var unknown = await host.Terminal.ExecuteAsync("crime missing", TestCancellation);
        var started = await host.Terminal.ExecuteAsync("crime Mug", TestCancellation);
        var activity = await host.Terminal.ExecuteAsync("activity", TestCancellation);
        var alreadyRunning = await host.Terminal.ExecuteAsync("crime mug", TestCancellation);

        Assert.Contains(list, entry => entry.Text == "Mug (mug): 4s, 2.1% success, $720.00");
        Assert.Contains(list, entry => entry.Text == "  Success: 3 Strength XP, 3 Defense XP, 3 Dexterity XP, 3 Agility XP");
        Assert.Contains(list, entry => entry.Text == "  Failure: 0.75 Strength XP, 0.75 Defense XP, 0.75 Dexterity XP, 0.75 Agility XP");
        Assert.Equal("Usage: crime [crime]", Assert.Single(usage).Text);
        Assert.Equal("Unknown crime: 'missing'.", Assert.Single(unknown).Text);
        Assert.Equal("Started crime Mug.", Assert.Single(started).Text);
        Assert.Equal(new ActivityTarget.Crime(GameContent.MugCrimeId), host.Game.Current.Activity!.Target);
        Assert.Equal("Active crime: Mug", activity[0].Text);
        Assert.Equal("Mode: Focused", activity[1].Text);
        Assert.StartsWith("Elapsed: 00:00 | Earned: $0.00 | 0 XP", activity[2].Text);
        Assert.Equal("Stop the current crime before starting another activity.", Assert.Single(alreadyRunning).Text);
        var stopped = await host.Terminal.ExecuteAsync("stop", TestCancellation);
        Assert.Equal("Activity stopped.", Assert.Single(stopped).Text);
        Assert.Null(host.Game.Current.Activity);
        var stopAgain = await host.Terminal.ExecuteAsync("stop", TestCancellation);
        Assert.Equal("No activity is active.", Assert.Single(stopAgain).Text);
    }

    [Fact]
    public async Task ExecuteAsync_Focus_ReturnsBackgroundActivityToFocusedMode()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);
        await host.Terminal.ExecuteAsync("study computer-science", TestCancellation);
        var background = await host.Game.SendAsync(
            new SetActivityModeCommand(ActivityMode.Background),
            NullByte.Core.Contracts.Actor.Terminal,
            TestCancellation);
        Assert.True(background.IsSuccess);

        var activity = await host.Terminal.ExecuteAsync("activity", TestCancellation);
        var focused = await host.Terminal.ExecuteAsync("focus", TestCancellation);
        Assert.Equal("Mode: Background", activity[1].Text);
        Assert.Equal("Activity switched to focused mode.", Assert.Single(focused).Text);
        Assert.Equal(ActivityMode.Focused, host.Game.Current.Activity!.Mode);
        await host.Terminal.ExecuteAsync("stop", TestCancellation);
        var focusIdle = await host.Terminal.ExecuteAsync("focus", TestCancellation);
        var backgroundCommand = await host.Terminal.ExecuteAsync("background", TestCancellation);
        Assert.Equal("No activity is active.", Assert.Single(focusIdle).Text);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(focusIdle).Kind);
        Assert.Contains("Unknown command", Assert.Single(backgroundCommand).Text);
    }

    [Fact]
    public async Task ExecuteAsync_StudyUntilInsufficientFunds_EmitsStopNotification()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);
        Assert.True((await host.Game.SendAsync(
            new EarnMoneyCommand(40m, "test"),
            NullByte.Core.Contracts.Actor.System,
            TestCancellation)).IsSuccess);
        var notification = new TaskCompletionSource<TerminalEntry>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = host.Terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text == "Activity stopped: insufficient funds.")
                notification.TrySetResult(entry);
        });

        await host.Terminal.ExecuteAsync("study algorithms", TestCancellation);
        host.Time.Advance(TimeSpan.FromSeconds(1.05));
        await host.Game.QueryAsync(new NullByte.Core.Gameplay.Player.GetMoneyQuery(), TestCancellation);

        var stopped = await notification.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(TerminalEntryKind.System, stopped.Kind);
        Assert.Null(host.Game.Current.Activity);
        Assert.Equal(0m, host.Game.Current.Player.Money);
        Assert.Equal(2d, host.Game.Current.Player.HackingExperience, 6);
    }

    [Fact]
    public async Task ExecuteAsync_StudyThatCrossesLevelThreshold_EmitsLevelNotification()
    {
        var threshold = HackingFormulas.CalculateExperienceForLevel(2, TestSetup.Starter.Balance);
        var setup = TestSetup.Starter with { StartingHackingExperience = threshold - 0.001d };
        using var host = TerminalTestHost.Create(loopOptions: StepOptions, setup: setup);
        var notification = new TaskCompletionSource<TerminalEntry>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = host.Terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text == "Hacking level increased to 2.")
                notification.TrySetResult(entry);
        });

        await host.Terminal.ExecuteAsync("study computer-science", TestCancellation);
        host.Time.Advance(TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new NullByte.Core.Gameplay.Player.GetMoneyQuery(), TestCancellation);

        var levelUp = await notification.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(TerminalEntryKind.System, levelUp.Kind);
        Assert.Equal(2, host.Game.Current.Player.HackingLevel);
    }

    [Fact]
    public async Task ActivityAsync_PublishedView_RendersStoredLabelsWithoutQueryingCatalogs()
    {
        var game = new FakeGame
        {
            QueryHandler = _ => throw new InvalidOperationException("activity must not query catalogs."),
            AsyncQueryHandler = (_, _) => throw new InvalidOperationException("activity must not query catalogs.")
        };
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("custom-course", "custom-facility"),
            new ActivityLabelView("Custom Course", "Custom Facility"),
            elapsed: TimeSpan.FromSeconds(65),
            moneySpent: 12.5m,
            experienceGained: ImmutableDictionary<string, double>.Empty.Add("hacking", 3.25d))));

        var commands = new NullByte.Presentation.Terminal.Commands.ActivityCommands(game);
        var entries = await commands.ActivityAsync(["activity"], TestCancellation);

        Assert.Equal("Active study: Custom Course at Custom Facility", entries[0].Text);
        Assert.Equal("Mode: Focused", entries[1].Text);
        Assert.Equal("Elapsed: 01:05 | Tuition: $12.50 | 3.25 Hacking XP", entries[2].Text);
    }
}
