using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.IO;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedShellViewModelTests
{
    private static (EnhancedShellViewModel Shell, FakeGame Game, IInterfaceSelection Selection, IDisposable[] Disposables)
        Create(TemporaryDirectory directory)
    {
        var game = new FakeGame();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        var terminalViewModel = new TerminalViewModel(
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        var shell = new EnhancedShellViewModel(
            game,
            terminalViewModel,
            activity,
            selection,
            saves: null,
            new ImmediateDispatcher());
        return (shell, game, selection, [shell, selection, terminalViewModel, activity]);
    }

    [Fact]
    public void Constructor_DefaultsToWorkspaceAndNavigatesBetweenWorkspaceAndSettings()
    {
        using var directory = new TemporaryDirectory();
        var (shell, _, _, disposables) = Create(directory);
        try
        {
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
            Assert.False(shell.IsSettingsPage);
            Assert.NotNull(shell.Workspace);
            Assert.NotNull(shell.Stats);
            Assert.NotNull(shell.Settings);

            shell.ShowSettingsCommand.Execute(null);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
            Assert.False(shell.IsWorkspacePage);
            Assert.True(shell.IsSettingsPage);

            shell.ShowWorkspaceCommand.Execute(null);
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.True(shell.IsWorkspacePage);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public void Activity_WhenBlocking_DisablesSettingsAndReturnsToWorkspace()
    {
        using var directory = new TemporaryDirectory();
        var (shell, game, _, disposables) = Create(directory);
        try
        {
            shell.ShowSettingsCommand.Execute(null);
            Assert.True(shell.IsSettingsPage);

            game.Publish(FakeGame.CreateView(activity: new ActivityView(
                ActivityKind.Study,
                "algorithms",
                "rothman-university",
                ActivityMode.Focused,
                TimeSpan.Zero,
                0m,
                System.Collections.Immutable.ImmutableDictionary<string, double>.Empty)));

            Assert.True(shell.IsWorkspacePage);
            Assert.False(shell.IsSettingsPage);
            Assert.False(shell.CanOpenSettings);
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public void Dispose_DisposesChildSubscriptionsAndStopsUpdates()
    {
        using var directory = new TemporaryDirectory();
        var (shell, game, _, disposables) = Create(directory);
        shell.Dispose();
        disposables[1].Dispose(); // selection owned by this test and not by shell
        disposables[2].Dispose();
        disposables[3].Dispose();
        var money = shell.Stats.MoneyDisplay;

        game.Publish(FakeGame.CreateView(new PlayerView(123m, "home", "home", string.Empty, 1, 0d)));

        Assert.Equal(money, shell.Stats.MoneyDisplay);
    }
}
