using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedWorkspaceViewModelTests
{
    private static (EnhancedWorkspaceViewModel Workspace, TerminalViewModel Terminal, ActivityPresenter Activity) Create(
        FakeGame game)
    {
        var terminal = new TerminalViewModel(
            game,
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
    public void Constructor_DefaultsToTerminalTab()
    {
        var game = new FakeGame();

        var (workspace, terminal, activity) = Create(game);
        using var _ = workspace;
        using var _terminal = terminal;
        using var _activity = activity;

        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
        Assert.True(workspace.CanSwitchTabs);
        Assert.Same(terminal, workspace.Terminal);
        Assert.Same(activity, workspace.Activity);
        Assert.NotNull(workspace.Journal);
        Assert.NotNull(workspace.Operation);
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

        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused)));

        Assert.True(workspace.IsTerminalTabActive);
        Assert.False(workspace.IsJournalTabActive);
        Assert.False(workspace.CanSwitchTabs);
        Assert.False(workspace.ShowJournalTabCommand.CanExecute(null));
        Assert.False(workspace.ShowTerminalTabCommand.CanExecute(null));
    }

    [Fact]
    public void Dispose_DisposesJournalAndStopsSessionUpdates()
    {
        var game = new FakeGame();
        var (workspace, terminal, activity) = Create(game);
        using var _terminal = terminal;
        using var _activity = activity;
        Assert.Equal(0, workspace.Journal.EntryCount);

        workspace.Dispose();
        game.Publish(FakeGame.CreateView(narrative:
        [
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false)
        ]));

        Assert.Equal(0, workspace.Journal.EntryCount);
        Assert.False(workspace.HasUnseenJournalEntries);
    }
}
