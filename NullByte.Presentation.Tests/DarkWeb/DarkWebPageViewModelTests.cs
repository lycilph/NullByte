using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests.DarkWeb;

public sealed class DarkWebPageViewModelTests
{
    private static ProgramOfferQueryResult Offer(
        string id,
        string name,
        decimal price,
        ProgramCategory category,
        string tagline,
        bool isOwned = false) =>
        new(
            id,
            name,
            $"Effect for {name}.",
            tagline,
            category,
            price,
            [new GrantUnlockEffect(UnlockIds.ActionNuke)],
            isOwned,
            isOwned ? ProgramAvailability.AlreadyOwned : ProgramAvailability.Available);

    private static ProgramCatalogQueryResult DefaultCatalog(bool nukeOwned = false) => new(
        [
            Offer("sqlinject", "SQLInject", 1500000m, ProgramCategory.PortOpener, "Poison the database."),
            Offer("brutessh", "BruteSSH", 1000m, ProgramCategory.PortOpener, "Force the front door.", true),
            Offer("httpworm", "HTTPWorm", 250000m, ProgramCategory.PortOpener, "Crawl every web port."),
            Offer("network-map", "Network Map Software", 500m, ProgramCategory.Network, "See the whole board.", true),
            Offer("relaysmtp", "relaySMTP", 50000m, ProgramCategory.PortOpener, "Bounce the mail relay."),
            Offer("nuke", "NUKE", 100m, ProgramCategory.Root, "One key. Every door.", nukeOwned),
            Offer("ftpcrack", "FTPCrack", 10000m, ProgramCategory.PortOpener, "Break the file vault.")
        ]);

    private static GameView View(decimal money, bool hostControls = true) =>
        FakeGame.CreateView(
            player: new PlayerView(money, "home", "home", string.Empty, 1, 0d),
            unlocked: hostControls ? [UnlockIds.HostControls] : []);

    private static (
        FakeGame Game,
        GameSession Session,
        DarkWebPageViewModel Page,
        List<IDisposable> Disposables) Create(
        Func<ProgramCatalogQueryResult>? catalog = null,
        decimal money = 4000m,
        bool hostControls = true)
    {
        var resolvedCatalog = catalog ?? (() => DefaultCatalog());
        var game = new FakeGame
        {
            QueryHandler = query => query is GetProgramCatalogQuery
                ? resolvedCatalog()
                : throw new NotSupportedException(query.GetType().Name)
        };
        game.Publish(View(money, hostControls));
        var session = new GameSession(game);
        var page = new DarkWebPageViewModel(session, new ImmediateDispatcher());
        return (game, session, page, [page, session]);
    }

    [Fact]
    public async Task ActivateAsync_LoadsCatalog_SortsAndMapsRowsFiltersWalletAndContext()
    {
        var (_, _, page, disposables) = Create(money: 142650m, hostControls: true);
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal("Program broker", page.Title);
        Assert.Equal(
            ["nuke", "network-map", "brutessh", "ftpcrack", "relaysmtp", "httpworm", "sqlinject"],
            page.Offers.Select(row => row.Id));
        Assert.Equal(7, page.TotalCount);
        Assert.Equal(2, page.OwnedCount);
        Assert.Equal("2 of 7 programs owned", page.OwnedSummaryText);
        Assert.Equal("$142,650.00", page.WalletText);
        Assert.Equal("2 of 7 programs owned. Balance $142,650.00.", page.ContextStatus);
        Assert.Equal(page.ContextStatus, page.StatusText);
        Assert.False(page.IsBusy);
        Assert.False(page.ShowEmptyState);

        var nuke = page.Offers[0];
        Assert.Equal("NUKE", nuke.Name);
        Assert.Equal("Effect for NUKE.", nuke.Description);
        Assert.Equal("One key. Every door.", nuke.Tagline);
        Assert.Equal(ProgramCategory.Root, nuke.Category);
        Assert.Equal("ROOT", nuke.CategoryLabel);
        Assert.Equal("$100", nuke.PriceText);
        Assert.False(nuke.IsOwned);
        Assert.True(nuke.CanBuy);
        Assert.False(nuke.IsUnaffordable);
        Assert.Equal("Buy", nuke.ButtonText);
        Assert.Equal("Buy NUKE for $100.", nuke.ButtonHelpText);
        Assert.Equal("Buy NUKE for $100", nuke.ButtonAutomationName);
        Assert.Equal("NUKE, ROOT, One key. Every door., $100, Buy", nuke.RowAutomationName);

        var networkMap = page.Offers[1];
        Assert.True(networkMap.IsOwned);
        Assert.False(networkMap.CanBuy);
        Assert.Equal("Acquired", networkMap.ButtonText);
        Assert.Equal("Already owned.", networkMap.ButtonHelpText);
        Assert.Equal("Acquired - already owned", networkMap.ButtonAutomationName);

        var sqlInject = page.Offers[6];
        Assert.False(sqlInject.CanBuy);
        Assert.True(sqlInject.IsUnaffordable);
        Assert.Equal("Can't afford", sqlInject.ButtonText);
        Assert.Equal("Need $1,357,350 more.", sqlInject.ButtonHelpText);
        Assert.Equal("Can't afford - need $1,357,350 more", sqlInject.ButtonAutomationName);

        Assert.Equal(
            [
                (ProgramListingFilter.All, "All offers", 7),
                (ProgramListingFilter.Network, "Network", 1),
                (ProgramListingFilter.PortOpeners, "Port openers", 5),
                (ProgramListingFilter.Root, "Root", 1),
                (ProgramListingFilter.Owned, "Owned", 2)
            ],
            page.Filters.Select(option => (option.Filter, option.Label, option.Count)));
        Assert.True(page.Filters[0].IsSelected);
        Assert.All(page.Filters.Skip(1), option => Assert.False(option.IsSelected));
        Assert.Equal("All offers, 7 programs", page.Filters[0].AutomationName);
    }

    [Fact]
    public async Task ActivateAsync_EqualPrices_SortByNameThenId()
    {
        var catalog = new ProgramCatalogQueryResult(
        [
            Offer("zeta", "Same", 500m, ProgramCategory.Utility, "Zeta."),
            Offer("beta", "Alpha", 500m, ProgramCategory.Utility, "Beta."),
            Offer("alpha", "Alpha", 500m, ProgramCategory.Utility, "Alpha."),
            Offer("cheap", "Cheap", 100m, ProgramCategory.Root, "Cheap.")
        ]);
        var (_, _, page, disposables) = Create(catalog: () => catalog);
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Equal(["cheap", "alpha", "beta", "zeta"], page.Offers.Select(row => row.Id));
    }

    [Fact]
    public async Task ApplyView_LiveMoneyChange_UpdatesExistingRowsInPlaceWithoutQueryOrCollectionChange()
    {
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 4000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        Assert.Equal(1, queries);

        var nuke = page.Offers.Single(row => row.Id == "nuke");
        var sqlInject = page.Offers.Single(row => row.Id == "sqlinject");
        var collectionChanges = 0;
        page.Offers.CollectionChanged += (_, _) => collectionChanges++;
        var nukeChanges = new List<string?>();
        nuke.PropertyChanged += (_, args) => nukeChanges.Add(args.PropertyName);

        Assert.True(nuke.CanBuy);

        game.Publish(View(50m, hostControls: true));

        Assert.Equal(1, queries);
        Assert.Equal(0, collectionChanges);
        Assert.Equal(7, page.Offers.Count);
        Assert.Same(nuke, page.Offers.Single(row => row.Id == "nuke"));
        Assert.Same(sqlInject, page.Offers.Single(row => row.Id == "sqlinject"));
        Assert.False(nuke.CanBuy);
        Assert.True(nuke.IsUnaffordable);
        Assert.Equal("Can't afford", nuke.ButtonText);
        Assert.Equal("Need $50 more.", nuke.ButtonHelpText);
        Assert.Equal("Can't afford - need $50 more", nuke.ButtonAutomationName);
        Assert.Contains(nameof(ProgramListingViewModel.CanBuy), nukeChanges);
        Assert.Contains(nameof(ProgramListingViewModel.ButtonText), nukeChanges);
        Assert.Contains(nameof(ProgramListingViewModel.IsUnaffordable), nukeChanges);
        Assert.Equal("$50.00", page.WalletText);
        Assert.Equal("2 of 7 programs owned. Balance $50.00.", page.ContextStatus);

        nukeChanges.Clear();
        game.Publish(View(200m, hostControls: true));

        Assert.Equal(1, queries);
        Assert.Equal(0, collectionChanges);
        Assert.Same(nuke, page.Offers.Single(row => row.Id == "nuke"));
        Assert.True(nuke.CanBuy);
        Assert.False(nuke.IsUnaffordable);
        Assert.Equal("Buy", nuke.ButtonText);
        Assert.Equal("Buy NUKE for $100.", nuke.ButtonHelpText);
        Assert.Equal("$200.00", page.WalletText);
        Assert.Contains(nameof(ProgramListingViewModel.CanBuy), nukeChanges);
        Assert.Contains(nameof(ProgramListingViewModel.ButtonText), nukeChanges);
    }

    [Fact]
    public async Task HostControlsGate_LocksRowsAndTakesPrecedenceOverFunds_ThenUnlockRefreshes()
    {
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 40m,
            hostControls: false);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        Assert.Equal(1, queries);
        Assert.Equal("Purchasing locked: requires host controls (host.controls).", page.ContextStatus);
        Assert.Equal("$40.00", page.WalletText);
        Assert.All(page.Offers, row =>
        {
            Assert.False(row.CanBuy);
            Assert.False(row.IsUnaffordable);
        });
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        Assert.Equal("Locked", nuke.ButtonText);
        Assert.Equal("Requires host controls (host.controls).", nuke.ButtonHelpText);
        Assert.Equal("Locked - requires host controls", nuke.ButtonAutomationName);

        await page.BuyCommand.ExecuteAsync(nuke);
        Assert.Empty(game.SentCommands);

        game.Publish(View(4000m, hostControls: true));
        Assert.Equal(2, queries);
        var unlockedNuke = page.Offers.Single(row => row.Id == "nuke");
        Assert.True(unlockedNuke.CanBuy);
        Assert.Equal("Buy", unlockedNuke.ButtonText);
        Assert.Equal("2 of 7 programs owned. Balance $4,000.00.", page.ContextStatus);
    }

    [Fact]
    public async Task SelectFilter_ChangesVisibleRowsAndCountsWithoutRequeryOrRowRecreation()
    {
        var queries = 0;
        var (_, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 142650m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        var collectionChanges = 0;
        page.Offers.CollectionChanged += (_, _) => collectionChanges++;

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.PortOpeners));

        Assert.Equal(1, queries);
        Assert.Equal(ProgramListingFilter.PortOpeners, page.ActiveFilter);
        Assert.True(page.Filters.Single(option => option.Filter == ProgramListingFilter.PortOpeners).IsSelected);
        Assert.False(page.Filters.Single(option => option.Filter == ProgramListingFilter.All).IsSelected);
        Assert.Equal(["brutessh", "ftpcrack", "relaysmtp", "httpworm", "sqlinject"], page.Offers.Select(row => row.Id));
        Assert.True(collectionChanges > 0);
        Assert.False(page.ShowEmptyState);

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Owned));
        Assert.Equal(["network-map", "brutessh"], page.Offers.Select(row => row.Id));
        Assert.Equal(1, queries);

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.All));
        Assert.Equal(7, page.Offers.Count);
        Assert.Same(nuke, page.Offers.Single(row => row.Id == "nuke"));
        Assert.Equal("All offers, 7 programs", page.Filters[0].AutomationName);
    }

    [Fact]
    public async Task SelectFilter_WhenNoMatch_ShowsFilterSpecificEmptyState()
    {
        var catalog = new ProgramCatalogQueryResult(
        [
            Offer("brutessh", "BruteSSH", 1000m, ProgramCategory.PortOpener, "Force the front door."),
            Offer("utility", "Utility Tool", 2000m, ProgramCategory.Utility, "Odd job.")
        ]);
        var (_, _, page, disposables) = Create(catalog: () => catalog, money: 500m, hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Owned));
        Assert.True(page.ShowEmptyState);
        Assert.Empty(page.Offers);
        Assert.Equal("You do not own any programs yet.", page.EmptyMessage);
        Assert.Equal(string.Empty, page.EmptyHint);

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Root));
        Assert.True(page.ShowEmptyState);
        Assert.Equal("No programs match this filter.", page.EmptyMessage);
        Assert.Equal("Switch back to All offers.", page.EmptyHint);
        Assert.Equal(0, page.Filters.Single(option => option.Filter == ProgramListingFilter.Root).Count);

        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.All));
        Assert.Equal(["brutessh", "utility"], page.Offers.Select(row => row.Id));
        Assert.Equal("UTILITY", page.Offers[1].CategoryLabel);
        Assert.False(page.ShowEmptyState);
    }

    [Fact]
    public async Task ActivateAsync_EmptyCatalog_ShowsEmptyStateAndContext()
    {
        var (_, _, page, disposables) = Create(
            catalog: () => new ProgramCatalogQueryResult([]),
            money: 1000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);

        await page.ActivateAsync();

        Assert.Empty(page.Offers);
        Assert.True(page.ShowEmptyState);
        Assert.Equal("No programs are available.", page.EmptyMessage);
        Assert.Equal(string.Empty, page.EmptyHint);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(0, page.OwnedCount);
        Assert.Equal("0 of 0 programs owned", page.OwnedSummaryText);
        Assert.Equal("$1,000.00", page.WalletText);
        Assert.Equal("No programs are available.", page.ContextStatus);
    }

    [Fact]
    public async Task BuyCommand_Available_SubmitsAsUiShowsSuccessAndReloadsInPlace()
    {
        var nukeOwned = false;
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog(nukeOwned);
            },
            money: 4000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        nukeOwned = true;
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<ProgramPurchaseResult>.Success(new ProgramPurchaseResult("nuke", "NUKE", 100m)));

        await page.BuyCommand.ExecuteAsync(nuke);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Ui, sent.Actor);
        var command = Assert.IsType<PurchaseProgramCommand>(sent.Command);
        Assert.Equal("nuke", command.ProgramId);
        Assert.Equal(2, queries);
        Assert.False(page.IsBusy);
        Assert.Equal("NUKE acquired for $100.", page.StatusText);
        Assert.Equal("3 of 7 programs owned. Balance $4,000.00.", page.ContextStatus);
        Assert.Same(nuke, page.Offers.Single(row => row.Id == "nuke"));
        Assert.True(nuke.IsOwned);
        Assert.False(nuke.CanBuy);
        Assert.Equal("Acquired", nuke.ButtonText);
        Assert.Equal("Already owned.", nuke.ButtonHelpText);
        Assert.Equal(3, page.OwnedCount);
        Assert.Equal(3, page.Filters.Single(option => option.Filter == ProgramListingFilter.Owned).Count);
        Assert.Equal("3 of 7 programs owned", page.OwnedSummaryText);

        game.Publish(View(3900m, hostControls: true));
        Assert.Equal("$3,900.00", page.WalletText);
        Assert.Equal("NUKE acquired for $100.", page.StatusText);
    }

    [Fact]
    public async Task BuyCommand_Rejected_ShowsCoreMessageWithoutReloadOrMutation()
    {
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 4000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<ProgramPurchaseResult>.Rejected("insufficient-funds", "SQLInject costs $1,500,000."));

        await page.BuyCommand.ExecuteAsync(nuke);

        Assert.Single(game.SentCommands);
        Assert.Equal(1, queries);
        Assert.False(page.IsBusy);
        Assert.Equal("SQLInject costs $1,500,000.", page.StatusText);
        Assert.False(nuke.IsOwned);
        Assert.True(nuke.CanBuy);
        Assert.Equal("$4,000.00", page.WalletText);
        Assert.Equal(2, page.OwnedCount);
    }

    [Fact]
    public async Task BuyCommand_Exception_ShowsExceptionMessageAndClearsBusy()
    {
        var (game, _, page, disposables) = Create(money: 4000m, hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        game.SendHandler = (_, _) => throw new InvalidOperationException("Broker unavailable.");

        await page.BuyCommand.ExecuteAsync(nuke);

        Assert.False(page.IsBusy);
        Assert.Equal("Broker unavailable.", page.StatusText);
        Assert.True(nuke.CanBuy);
    }

    [Fact]
    public async Task BuyCommand_Busy_DisablesButtonsInPlaceAndIgnoresSecondClick()
    {
        var completion = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (game, _, page, disposables) = Create(money: 4000m, hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        var nuke = page.Offers.Single(row => row.Id == "nuke");
        var networkMap = page.Offers.Single(row => row.Id == "network-map");
        game.SendHandler = (_, _) => completion.Task;

        var first = page.BuyCommand.ExecuteAsync(nuke);

        Assert.True(page.IsBusy);
        Assert.False(nuke.CanBuy);
        Assert.Equal("Buy", nuke.ButtonText);
        Assert.Equal("Busy.", nuke.ButtonHelpText);
        Assert.Equal("Buy - busy", nuke.ButtonAutomationName);
        Assert.False(networkMap.CanBuy);
        Assert.Equal("Acquired", networkMap.ButtonText);

        await page.BuyCommand.ExecuteAsync(page.Offers.Single(row => row.Id == "ftpcrack"));
        Assert.Single(game.SentCommands);

        completion.SetResult(CommandResult<ProgramPurchaseResult>.Success(new ProgramPurchaseResult("nuke", "NUKE", 100m)));
        await first;

        Assert.False(page.IsBusy);
        Assert.Equal("NUKE acquired for $100.", page.StatusText);
    }

    [Fact]
    public async Task BuyCommand_DisabledRows_DoNotSubmit()
    {
        var (game, _, page, disposables) = Create(money: 4000m, hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();

        await page.BuyCommand.ExecuteAsync(page.Offers.Single(row => row.Id == "network-map"));
        await page.BuyCommand.ExecuteAsync(page.Offers.Single(row => row.Id == "sqlinject"));
        await page.BuyCommand.ExecuteAsync(null);

        Assert.Empty(game.SentCommands);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task FilterAndRows_SurvivePageSwitch_AndPrestigeKeepsFilterWithReload()
    {
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 4000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Root));
        Assert.Equal(["nuke"], page.Offers.Select(row => row.Id));

        page.Deactivate();
        await page.ActivateAsync();
        Assert.Equal(2, queries);
        Assert.Equal(ProgramListingFilter.Root, page.ActiveFilter);
        Assert.Equal(["nuke"], page.Offers.Select(row => row.Id));

        game.Emit(new PrestigeCompleted(1));
        Assert.Equal(3, queries);
        Assert.Equal(ProgramListingFilter.Root, page.ActiveFilter);
        Assert.Equal(["nuke"], page.Offers.Select(row => row.Id));
    }

    [Fact]
    public async Task RuntimeReplacement_ResetsFilterCatalogStateAndReloadsNewRuntime()
    {
        var (_, session, page, disposables) = Create(money: 142650m, hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Root));
        Assert.Equal(["nuke"], page.Offers.Select(row => row.Id));

        var replacement = new FakeGame
        {
            QueryHandler = query => query is GetProgramCatalogQuery
                ? new ProgramCatalogQueryResult(
                [
                    Offer("fresh", "Fresh Tool", 250m, ProgramCategory.Utility, "Fresh start.")
                ])
                : throw new NotSupportedException(query.GetType().Name)
        };
        replacement.Publish(View(900m, hostControls: false));
        session.Replace(replacement);

        Assert.Equal(ProgramListingFilter.All, page.ActiveFilter);
        Assert.True(page.Filters.Single(option => option.Filter == ProgramListingFilter.All).IsSelected);
        Assert.Equal(["fresh"], page.Offers.Select(row => row.Id));
        Assert.Equal("Fresh Tool", page.Offers[0].Name);
        Assert.Equal("$900.00", page.WalletText);
        Assert.Equal(0, page.OwnedCount);
        Assert.Equal("0 of 1 programs owned", page.OwnedSummaryText);
        Assert.Equal("Purchasing locked: requires host controls (host.controls).", page.ContextStatus);
        Assert.False(page.ShowEmptyState);
        Assert.Equal("UTILITY", page.Offers[0].CategoryLabel);

        page.Deactivate();
        page.Dispose();
    }

    [Fact]
    public async Task ProgramEvents_TriggerReload()
    {
        var queries = 0;
        var (game, _, page, disposables) = Create(
            catalog: () =>
            {
                queries++;
                return DefaultCatalog();
            },
            money: 4000m,
            hostControls: true);
        using var _ = new DisposeAll(disposables);
        await page.ActivateAsync();
        Assert.Equal(1, queries);

        game.Emit(new ProgramPurchased("nuke", 100m));
        Assert.Equal(2, queries);

        game.Emit(new UnlockGranted(UnlockIds.NetworkMapTool, Lifetime.Permanent));
        Assert.Equal(3, queries);
    }

    private sealed class DisposeAll(IEnumerable<IDisposable> disposables) : IDisposable
    {
        private readonly IDisposable[] items = disposables.Reverse().ToArray();

        public void Dispose()
        {
            foreach (var item in items)
                item.Dispose();
        }
    }
}
