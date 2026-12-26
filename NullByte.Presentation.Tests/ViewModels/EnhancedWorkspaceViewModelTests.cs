using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedWorkspaceViewModelTests
{
    private static (EnhancedWorkspaceViewModel Workspace, TerminalViewModel Terminal, ActivityPresenter Activity) Create(
        FakeGame game)
    {
        var terminal = new TerminalViewModel(
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        var workspace = new EnhancedWorkspaceViewModel(
            game,
            terminal,
            activity,
            new ImmediateDispatcher());
        return (workspace, terminal, activity);
    }

    [Fact]
    public void Constructor_DefaultsToTerminalTabAndTracksElapsedTime()
    {
        var game = new FakeGame
        {
            Clock = new GameClock(TimeSpan.FromSeconds(65), 1d, false)
        };

        var (workspace, terminal, activity) = Create(game);
        using var _ = workspace;
        using var _terminal = terminal;
        using var _activity = activity;

        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
        Assert.Equal("01:05", workspace.ElapsedTimeDisplay);
        Assert.Same(terminal, workspace.Terminal);
        Assert.Same(activity, workspace.Activity);

        game.Publish(
            FakeGame.CreateView(),
            new GameClock(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(2), 1d, false));

        Assert.Equal("01:00:02", workspace.ElapsedTimeDisplay);
    }

    [Fact]
    public async Task ShowJournalTab_ToSwitchTabsAndMarksUnseenEntriesSeen()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(narrative:
        [
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false)
        ]));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        var (workspace, terminal, activity) = Create(game);
        using var _ = workspace;
        using var _terminal = terminal;
        using var _activity = activity;

        Assert.True(workspace.HasUnseenJournalEntries);

        await workspace.ShowJournalTabCommand.ExecuteAsync(null);

        Assert.False(workspace.IsTerminalTabActive);
        Assert.True(workspace.IsJournalTabActive);
        var command = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, command.Actor);
        Assert.Equal(1, Assert.IsType<MarkNarrativeSeenCommand>(command.Command).EntryId);

        workspace.ShowTerminalTabCommand.Execute(null);
        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
    }

    [Fact]
    public async Task Activity_WhenBlocking_DisablesTabSwitchingAndReturnsToTerminalTab()
    {
        var game = new FakeGame();
        var (workspace, terminal, activity) = Create(game);
        using var _ = workspace;
        using var _terminal = terminal;
        using var _activity = activity;
        await workspace.ShowJournalTabCommand.ExecuteAsync(null);
        Assert.True(workspace.IsJournalTabActive);

        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.Study,
            "algorithms",
            "rothman-university",
            ActivityMode.Focused,
            TimeSpan.Zero,
            0m,
            System.Collections.Immutable.ImmutableDictionary<string, double>.Empty)));

        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
        Assert.False(workspace.CanSwitchTabs);
        Assert.False(workspace.ShowJournalTabCommand.CanExecute(null));
        Assert.False(workspace.ShowTerminalTabCommand.CanExecute(null));
    }

    [Fact]
    public async Task CloudTab_IsAlwaysAvailableAndBlockedActivityReturnsToTerminal()
    {
        var game = new FakeGame();
        var (workspace, terminal, activity) = Create(game);
        using var _ = workspace;
        using var _terminal = terminal;
        using var _activity = activity;

        workspace.ShowCloudTabCommand.Execute(null);
        Assert.True(workspace.IsCloudTabActive);
        Assert.False(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
        Assert.False(workspace.IsBotnetTabActive);
        Assert.NotNull(workspace.Cloud);

        await workspace.ShowJournalTabCommand.ExecuteAsync(null);
        Assert.False(workspace.IsCloudTabActive);
        Assert.True(workspace.IsJournalTabActive);

        workspace.ShowCloudTabCommand.Execute(null);
        game.Publish(FakeGame.CreateView(activity: new ActivityView(
            ActivityKind.Study,
            "algorithms",
            "rothman-university",
            ActivityMode.Focused,
            TimeSpan.Zero,
            0m,
            System.Collections.Immutable.ImmutableDictionary<string, double>.Empty)));

        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsCloudTabActive);
        Assert.False(workspace.ShowCloudTabCommand.CanExecute(null));
        Assert.False(workspace.CanSwitchTabs);
    }

    [Fact]
    public void Dispose_StopsApplyingSessionUpdates()
    {
        var game = new FakeGame();
        var (workspace, terminal, activity) = Create(game);
        using var _terminal = terminal;
        using var _activity = activity;
        var elapsed = workspace.ElapsedTimeDisplay;

        workspace.Dispose();
        game.Publish(
            FakeGame.CreateView(),
            new GameClock(TimeSpan.FromMinutes(5), 1d, false));

        Assert.Equal(elapsed, workspace.ElapsedTimeDisplay);
    }
}
