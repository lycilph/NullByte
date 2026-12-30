#pragma warning disable xUnit1051
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;


using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedShellEditorTests
{
    private static (EnhancedShellViewModel Shell, ActivityPresenter Activity, FakeGame Game) Create(
        out List<IDisposable> disposables)
    {
        var game = new FakeGame();
        game.QueryHandler = query => query switch
        {
            GetDirectoryListingQuery listing => new DirectoryListingQueryResult(
                listing.Hostname,
                listing.Directory,
                []),
            _ => null
        };
        var session = new GameSession(game);
        var terminal = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        var activity = new ActivityPresenter(session, new ImmediateDispatcher());
        var shell = new EnhancedShellViewModel(
            session,
            terminal,
            activity,
            new StubInterfaceSelection(InterfaceKind.Enhanced),
            saves: null,
            new ImmediateDispatcher());
        disposables = [shell, terminal, activity, session];
        return (shell, activity, game);
    }

    [Fact]
    public async Task OpenEditorAndBack_ReplacesShellContentAndReturnsToOriginPage()
    {
        var (shell, _, _) = Create(out var disposables);
        try
        {
            shell.ShowSettingsCommand.Execute(null);
            await shell.OpenEditorCommand.ExecuteAsync(null);

            Assert.True(shell.IsEditorActive);
            Assert.False(shell.IsShellContentVisible);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
            Assert.True(shell.Editor.BackCommand.CanExecute(null));

            shell.Editor.BackCommand.Execute(null);

            Assert.False(shell.IsEditorActive);
            Assert.True(shell.IsShellContentVisible);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task FocusedActivityBlocking_DismissesEditorAndDisablesEntry()
    {
        var (shell, _, game) = Create(out var disposables);
        try
        {
            await shell.OpenEditorCommand.ExecuteAsync(null);
            Assert.True(shell.IsEditorActive);

            game.Publish(FakeGame.CreateView(
                activity: TestActivity.View(
                    new ActivityTarget.Study("algorithms", "rothman-university"),
                    new ActivityLabelView("Algorithms", "Rothman University"),
                    ActivityMode.Focused)));

            Assert.False(shell.IsEditorActive);
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.CanOpenEditor);
            Assert.False(shell.OpenEditorCommand.CanExecute(null));
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }
}
