using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedShellNetworkMapTests
{
    private static (EnhancedShellViewModel Shell, NetworkMapTestHost Host, StubInterfaceSelection Interfaces, FakeNewGameService NewGames, IDisposable[] Disposables)
        Create(FakeNewGameService? newGames = null, StubInterfaceSelection? interfaces = null)
    {
        var host = new NetworkMapTestHost();
        var terminal = new TerminalViewModel(
            host.Game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(host.Game));
        var activity = new ActivityPresenter(host.Session, new ImmediateDispatcher());
        interfaces ??= new StubInterfaceSelection(InterfaceKind.Enhanced);
        newGames ??= new FakeNewGameService();
        var shell = new EnhancedShellViewModel(
            host.Session,
            terminal,
            activity,
            interfaces,
            saves: null,
            new ImmediateDispatcher(),
            newGames: newGames);
        return (shell, host, interfaces, newGames, [shell, terminal, activity, host]);
    }

    private static void DisposeAll(IDisposable[] disposables)
    {
        foreach (var disposable in disposables)
            disposable.Dispose();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
                return;
            await Task.Yield();
        }
        Assert.Fail("Condition was not reached.");
    }

    [Fact]
    public async Task RailAction_VisibleOnlyWithNetworkMapUnlock()
    {
        var (shell, host, _, _, disposables) = Create();
        try
        {
            Assert.True(shell.IsNetworkMapVisible);
            Assert.True(shell.ShowNetworkMapCommand.CanExecute(null));

            host.Unlocked.Remove(UnlockIds.NetworkMapTool);
            host.PublishView();

            Assert.False(shell.IsNetworkMapVisible);
            Assert.False(shell.ShowNetworkMapCommand.CanExecute(null));

            host.Unlocked.Add(UnlockIds.NetworkMapTool);
            host.PublishView();
            Assert.True(shell.IsNetworkMapVisible);
            Assert.True(shell.ShowNetworkMapCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task ShowNetworkMap_OpensFullWindowAndBackReturnsToOriginWithStateIntact()
    {
        var (shell, host, _, _, disposables) = Create();
        try
        {
            shell.ShowSettingsCommand.Execute(null);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);

            await shell.ShowNetworkMapCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.NetworkMap, shell.SelectedPage);
            Assert.True(shell.IsNetworkMapPage);
            Assert.False(shell.IsShellContentVisible);
            Assert.True(shell.NetworkMap.IsActive);
            Assert.Equal(8, shell.NetworkMap.AllServers.Count);
            Assert.True(shell.CloseNetworkMapCommand.CanExecute(null));

            shell.NetworkMap.SearchText = "meridian";
            shell.NetworkMap.SelectServerCommand.Execute(
                shell.NetworkMap.AllServers.Single(node => node.Hostname == "meridian-bank"));

            await shell.CloseNetworkMapCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
            Assert.False(shell.IsNetworkMapPage);
            Assert.True(shell.IsShellContentVisible);
            Assert.False(shell.NetworkMap.IsActive);
            Assert.Equal("meridian", shell.NetworkMap.SearchText);
            Assert.Equal("meridian-bank", shell.NetworkMap.SelectedServer?.Hostname);
            Assert.False(shell.CloseNetworkMapCommand.CanExecute(null));
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task FocusedActivityBlocking_ClosesMapAndRefusesOpeningUntilUnblocked()
    {
        var (shell, host, _, _, disposables) = Create();
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            Assert.True(shell.IsNetworkMapPage);

            host.Game.Publish(host.BuildView() with
            {
                Activity = TestActivity.View(
                    new ActivityTarget.Study("algorithms", "rothman-university"),
                    new ActivityLabelView("Algorithms", "Rothman University"),
                    ActivityMode.Focused)
            });

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.IsNetworkMapPage);
            Assert.False(shell.NetworkMap.IsActive);
            Assert.False(shell.ShowNetworkMapCommand.CanExecute(null));
            Assert.True(shell.IsShellContentVisible);

            host.Game.Publish(host.BuildView());
            Assert.True(shell.ShowNetworkMapCommand.CanExecute(null));
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task NewGameStart_ClosesMapAndReturnsToWorkspaceTerminal()
    {
        var newGames = new FakeNewGameService();
        var (shell, host, _, _, disposables) = Create(newGames);
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            Assert.True(shell.IsNetworkMapPage);

            newGames.RaiseGameStarted();

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.IsNetworkMapPage);
            Assert.False(shell.NetworkMap.IsActive);
            Assert.True(shell.Workspace.IsTerminalTabActive);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task InterfaceSwitchToClassic_ClosesMap()
    {
        var (shell, _, interfaces, _, disposables) = Create();
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            Assert.True(shell.IsNetworkMapPage);

            interfaces.SetEffective(InterfaceKind.Classic);

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.IsNetworkMapPage);
            Assert.False(shell.NetworkMap.IsActive);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task RuntimeReplacement_WithUnlockStillEffective_KeepsMapOpenAndReloads()
    {
        var (shell, host, _, _, disposables) = Create();
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            var replacement = new FakeGame
            {
                QueryHandler = query => query is GetNetworkOverviewQuery
                    ? new NetworkOverviewQueryResult(
                        1,
                        [new NetworkServerSummaryQueryResult(
                            new ServerId(Guid.NewGuid()),
                            "fresh",
                            [],
                            true,
                            HasRootAccess: true,
                            OpenedPortCount: 1,
                            RequiredPortCount: 1)])
                    : throw new NotSupportedException(query.GetType().Name)
            };
            replacement.AsyncQueryHandler = (query, _) => Task.FromResult(replacement.QueryHandler!(query));
            replacement.Publish(FakeGame.CreateView(
                player: new PlayerView(0m, "fresh", "fresh", string.Empty, 1, 0d, DiscoveredServerCount: 1),
                unlocked: [UnlockIds.NetworkMapTool, UnlockIds.NetworkConnect]));

            host.Session.Replace(replacement);

            await WaitUntilAsync(() =>
                shell.NetworkMap.AllServers.Count == 1
                && shell.NetworkMap.AllServers[0].Hostname == "fresh");

            Assert.True(shell.IsNetworkMapPage);
            Assert.False(shell.IsShellContentVisible);
            Assert.True(shell.NetworkMap.IsActive);
            Assert.Equal("fresh", shell.NetworkMap.SelectedServer?.Hostname);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task RuntimeReplacement_WithoutUnlock_ClosesMapToWorkspace()
    {
        var (shell, host, _, _, disposables) = Create();
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            var replacement = new FakeGame();
            host.Session.Replace(replacement);

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.IsNetworkMapPage);
            Assert.False(shell.NetworkMap.IsActive);
            Assert.True(shell.IsShellContentVisible);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    [Fact]
    public async Task DisposeShell_DeactivatesNetworkMap()
    {
        var (shell, _, _, _, disposables) = Create();
        try
        {
            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            Assert.True(shell.NetworkMap.IsActive);

            shell.Dispose();

            Assert.False(shell.NetworkMap.IsActive);
        }
        finally
        {
            DisposeAll(disposables);
        }
    }

    private sealed class FakeNewGameService : INewGameService
    {
        public event Action? GameStarted;

        public Task<NewGameResult> StartNewGameAsync(
            GameMode mode,
            CancellationToken cancellationToken = default)
        {
            GameStarted?.Invoke();
            return Task.FromResult(NewGameResult.Success());
        }

        public void RaiseGameStarted() => GameStarted?.Invoke();
    }
}
