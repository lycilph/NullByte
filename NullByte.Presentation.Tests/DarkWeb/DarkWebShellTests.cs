using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.DarkWeb;

public sealed class DarkWebShellTests
{
    private static ProgramOfferQueryResult NetworkMapOffer(bool isOwned = false) =>
        new(
            "network-map",
            "Network Map Software",
            "Unlocks the discovered network map.",
            "See the whole board.",
            ProgramCategory.Network,
            500m,
            [new GrantUnlockEffect(UnlockIds.NetworkMapTool)],
            isOwned,
            isOwned ? ProgramAvailability.AlreadyOwned : ProgramAvailability.Available);

    private static ProgramCatalogQueryResult Catalog(bool networkMapOwned = false) =>
        new([NetworkMapOffer(networkMapOwned)]);

    private static GameView View(decimal money = 1000m, params string[] unlocks) =>
        FakeGame.CreateView(
            player: new PlayerView(money, "home", "home", string.Empty, 1, 0d),
            unlocked: [.. unlocks]);

    private static (
        FakeGame Game,
        EnhancedShellViewModel Shell,
        ActivityPresenter Activity,
        List<IDisposable> Disposables) Create(
        Func<ProgramCatalogQueryResult>? catalog = null,
        Func<string[]>? unlocks = null,
        decimal money = 1000m)
    {
        var resolvedCatalog = catalog ?? (() => Catalog());
        var resolvedUnlocks = unlocks ?? (() => [UnlockIds.HostControls]);
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetProgramCatalogQuery => resolvedCatalog(),
                GetDialogueEntriesQuery => new DialogueEntriesQueryResult([]),
                GetNetworkOverviewQuery => new NetworkOverviewQueryResult(0, []),
                GetActivityCatalogQuery => new ActivityCatalogQueryResult([], [], [], []),
                _ => throw new NotSupportedException(query.GetType().Name)
            }
        };
        game.Publish(View(money, resolvedUnlocks()));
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

    private static ActivityView FocusedStudy() =>
        TestActivity.View(
            new ActivityTarget.Study("algorithms", "rothman-university"),
            new ActivityLabelView("Algorithms", "Rothman University"),
            ActivityMode.Focused);

    [Fact]
    public async Task ShowDarkWeb_AlwaysVisibleAndSelectableWithoutUnlocks()
    {
        var (_, shell, _, disposables) = Create(unlocks: () => []);
        try
        {
            Assert.True(shell.ShowDarkWebCommand.CanExecute(null));
            Assert.False(shell.IsDarkWebPage);
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);

            await shell.ShowDarkWebCommand.ExecuteAsync(null);

            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.IsDarkWebPage);
            Assert.True(shell.DarkWeb.IsActive);
            Assert.Single(shell.DarkWeb.Offers);
            Assert.False(shell.DarkWeb.ShowEmptyState);

            shell.ShowSettingsCommand.Execute(null);
            Assert.Equal(EnhancedPage.Settings, shell.SelectedPage);
            Assert.False(shell.DarkWeb.IsActive);

            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task FocusedActivity_BlocksDarkWebAndFallsBackToWorkspace()
    {
        var (game, shell, _, disposables) = Create();
        try
        {
            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);

            game.Publish(FakeGame.CreateView(
                player: new PlayerView(1000m, "home", "home", string.Empty, 1, 0d),
                unlocked: [UnlockIds.HostControls],
                activity: FocusedStudy()));

            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.DarkWeb.IsActive);
            Assert.True(shell.ShowWorkspaceCommand.CanExecute(null));
            Assert.False(shell.ShowDarkWebCommand.CanExecute(null));
            Assert.False(shell.ShowSettingsCommand.CanExecute(null));

            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.Workspace, shell.SelectedPage);
            Assert.False(shell.DarkWeb.IsActive);

            game.Publish(FakeGame.CreateView(
                player: new PlayerView(1000m, "home", "home", string.Empty, 1, 0d),
                unlocked: [UnlockIds.HostControls]));

            Assert.True(shell.ShowDarkWebCommand.CanExecute(null));
            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task ReturningFromSystemOrNetworkMap_ReactivatesDarkWeb()
    {
        var (_, shell, _, disposables) = Create(
            unlocks: () => [UnlockIds.HostControls, UnlockIds.NetworkMapTool]);
        try
        {
            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            await shell.ShowSystemCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.System, shell.SelectedPage);
            Assert.False(shell.DarkWeb.IsActive);

            await shell.CloseSystemCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);

            await shell.ShowNetworkMapCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.NetworkMap, shell.SelectedPage);
            Assert.False(shell.DarkWeb.IsActive);

            await shell.CloseNetworkMapCommand.ExecuteAsync(null);
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task ShellDispose_DisposesDarkWebPage()
    {
        var (_, shell, _, disposables) = Create();
        try
        {
            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.True(shell.DarkWeb.IsActive);

            shell.Dispose();

            Assert.False(shell.DarkWeb.IsActive);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }

    [Fact]
    public async Task PurchasingNetworkMap_RevealsNetworkMapRailEntry()
    {
        var owned = false;
        var (game, shell, _, disposables) = Create(
            catalog: () => Catalog(owned),
            unlocks: () => [UnlockIds.HostControls, UnlockIds.NetworkMapTool],
            money: 1000m);
        try
        {
            // Start without the network map unlock, then let the purchase grant it.
            game.Publish(View(1000m, UnlockIds.HostControls));
            game.SendHandler = (_, _) =>
            {
                owned = true;
                return Task.FromResult<object?>(
                    CommandResult<ProgramPurchaseResult>.Success(
                        new ProgramPurchaseResult("network-map", "Network Map Software", 500m)));
            };

            await shell.ShowDarkWebCommand.ExecuteAsync(null);
            Assert.False(shell.IsNetworkMapVisible);
            Assert.False(shell.ShowNetworkMapCommand.CanExecute(null));

            var offer = Assert.Single(shell.DarkWeb.Offers);
            await shell.DarkWeb.BuyCommand.ExecuteAsync(offer);

            game.Publish(View(500m, UnlockIds.HostControls, UnlockIds.NetworkMapTool));

            Assert.True(shell.IsNetworkMapVisible);
            Assert.True(shell.ShowNetworkMapCommand.CanExecute(null));
            Assert.Equal(EnhancedPage.DarkWeb, shell.SelectedPage);
            Assert.True(shell.DarkWeb.IsActive);
            Assert.Equal("Network Map Software acquired for $500.", shell.DarkWeb.StatusText);
        }
        finally
        {
            foreach (var disposable in disposables)
                disposable.Dispose();
        }
    }
}
