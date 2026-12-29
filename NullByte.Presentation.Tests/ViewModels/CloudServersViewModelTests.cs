using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class CloudServersViewModelTests
{
    private static readonly int[] Tiers = [8, 16, 32];

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static ServerId Id(string label)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(label));
        var value = new Guid(bytes);
        if (value == Guid.Empty)
            value = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
        return new ServerId(value);
    }

    private static GameView View(decimal money, CloudServersQueryResult? cloud) =>
        FakeGame.CreateView(
            player: new PlayerView(money, "home", "home", string.Empty, 1, 0d),
            cloudServers: cloud is null
                ? null
                : new CloudServersView(
                    cloud.ServerCount,
                    cloud.MaximumCount,
                    cloud.RamTiers,
                    cloud.PurchaseCosts,
                    cloud.Servers
                        .Select(server => new CloudServerView(
                            server.ServerId,
                            server.Hostname,
                            server.RamGb,
                            server.NextRamGb,
                            server.NextUpgradeCost))
                        .ToImmutableArray()));

    private static CloudServersQueryResult Cloud(
        int count,
        int maximum,
        decimal?[] costs,
        params CloudServerQueryResult[] servers) =>
        new(
            count,
            maximum,
            [.. Tiers],
            [.. costs],
            [.. servers]);

    private static CloudServerQueryResult Server(
        string id,
        string hostname,
        int ramGb,
        int? nextRamGb = 16,
        decimal? nextUpgradeCost = 50_000m) =>
        new(Id(id), hostname, ramGb, nextRamGb, nextUpgradeCost);

    [Fact]
    public void Projection_UpdatesSummaryTiersCostsAndPurchaseEnablement()
    {
        var game = new FakeGame();
        game.Publish(View(100_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());

        Assert.Equal("0/5", viewModel.ServerCountDisplay);
        Assert.Equal("$100,000.00", viewModel.MoneyDisplay);
        Assert.Equal(new[] { 8, 16, 32 }, viewModel.RamTiers);
        Assert.Equal(8, viewModel.SelectedRamGb);
        Assert.Equal(100_000m, viewModel.SelectedPurchaseCost);
        Assert.Equal("$100,000", viewModel.PurchaseCostDisplay);
        Assert.False(viewModel.CanPurchase);
        Assert.False(viewModel.PurchaseCommand.CanExecute(null));

        viewModel.PurchaseHostname = "my-cloud";
        Assert.True(viewModel.CanPurchase);
        Assert.True(viewModel.PurchaseCommand.CanExecute(null));

        viewModel.SelectedRamGb = 16;
        Assert.Equal(150_000m, viewModel.SelectedPurchaseCost);
        Assert.False(viewModel.CanPurchase);

        game.Publish(View(200_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        Assert.True(viewModel.CanPurchase);
        Assert.Equal("$200,000.00", viewModel.MoneyDisplay);

        game.Publish(View(200_000m, Cloud(5, 5, [null, null, null])));
        Assert.Equal("5/5", viewModel.ServerCountDisplay);
        Assert.Equal("limit reached", viewModel.PurchaseCostDisplay);
        Assert.Null(viewModel.SelectedPurchaseCost);
        Assert.False(viewModel.CanPurchase);
    }

    [Fact]
    public void PurchaseEnablement_RequiresAvailableCostAndFunds()
    {
        var game = new FakeGame();
        game.Publish(View(100_000m, Cloud(0, 5, [100_000m, null, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        viewModel.PurchaseHostname = "  cloud  ";

        Assert.True(viewModel.CanPurchase);
        viewModel.SelectedRamGb = 16;
        Assert.Equal("unavailable", viewModel.PurchaseCostDisplay);
        Assert.False(viewModel.CanPurchase);

        viewModel.SelectedRamGb = 32;
        Assert.False(viewModel.CanPurchase);
        game.Publish(View(300_000m, Cloud(0, 5, [100_000m, null, 250_000m])));
        Assert.True(viewModel.CanPurchase);
    }

    [Fact]
    public async Task PurchaseCommand_Succeeds_SendsUiCommandRefreshesAndReportsStatus()
    {
        var game = new FakeGame();
        game.Publish(View(200_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        viewModel.PurchaseHostname = "  my-cloud  ";
        var sent = new List<(object Command, Actor Actor)>();
        game.SendHandler = (command, actor) =>
        {
            sent.Add((command, actor));
            return Task.FromResult<object?>(CommandResult<CloudServerResult>.Success(
                new CloudServerResult(Id("cloud-1"), "my-cloud", 8, 100_000m)));
        };
        game.QueryHandler = query =>
            query is GetCloudServersQuery
                ? Cloud(1, 5, [200_000m, 250_000m, 350_000m], Server("cloud-1", "my-cloud", 8))
                : null;

        await viewModel.PurchaseCommand.ExecuteAsync(null);

        var command = Assert.IsType<PurchaseCloudServerCommand>(Assert.Single(sent).Command);
        Assert.Equal(Actor.Ui, sent[0].Actor);
        Assert.Equal("my-cloud", command.Hostname);
        Assert.Equal(8, command.RamGb);
        Assert.Equal("Purchased cloud server my-cloud (8 GB) for $100,000.", viewModel.Status);
        Assert.Equal(string.Empty, viewModel.PurchaseHostname);
        var item = Assert.Single(viewModel.Servers);
        Assert.Equal("my-cloud", item.Hostname);
        Assert.Equal("8 GB", item.RamDisplay);
        Assert.True(item.CanUpgrade);
        Assert.Equal("1/5", viewModel.ServerCountDisplay);
    }

    [Fact]
    public async Task PurchaseCommand_Rejected_ReportsCoreMessageWithoutMutation()
    {
        var game = new FakeGame();
        game.Publish(View(100_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        viewModel.PurchaseHostname = "my-cloud";
        Assert.True(viewModel.CanPurchase);
        var queries = 0;
        game.SendHandler = (command, actor) =>
            Task.FromResult<object?>(CommandResult<CloudServerResult>.Rejected(
                "insufficient-funds",
                "A 8 GB cloud server costs $100,000."));
        game.QueryHandler = query =>
        {
            queries++;
            return Cloud(0, 5, [100_000m, 150_000m, 250_000m]);
        };

        await viewModel.PurchaseCommand.ExecuteAsync(null);

        Assert.Equal("A 8 GB cloud server costs $100,000.", viewModel.Status);
        Assert.Equal("my-cloud", viewModel.PurchaseHostname);
        Assert.Empty(viewModel.Servers);
        Assert.Equal(0, queries);
    }

    [Fact]
    public async Task ItemCommands_EnableByNextTierAffordabilityAndSendUiCommands()
    {
        var game = new FakeGame();
        game.Publish(View(
            100_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("first", "alpha", 8, 16, 50_000m),
                Server("second", "beta", 256, null, null))));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());

        var alpha = viewModel.Servers[0];
        var beta = viewModel.Servers[1];
        Assert.True(alpha.CanUpgrade);
        Assert.True(alpha.UpgradeCommand.CanExecute(null));
        Assert.False(beta.CanUpgrade);
        Assert.False(beta.UpgradeCommand.CanExecute(null));
        Assert.Equal("Max RAM", beta.UpgradeLabel);

        game.Publish(View(
            40_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("first", "alpha", 8, 16, 50_000m),
                Server("second", "beta", 256, null, null))));
        Assert.False(alpha.CanUpgrade);
        Assert.False(alpha.UpgradeCommand.CanExecute(null));

        game.Publish(View(
            100_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("first", "alpha", 8, 16, 50_000m),
                Server("second", "beta", 256, null, null))));
        var sent = new List<(object Command, Actor Actor)>();
        game.SendHandler = (command, actor) =>
        {
            sent.Add((command, actor));
            return Task.FromResult<object?>(CommandResult<CloudServerResult>.Success(
                new CloudServerResult(Id("first"), "alpha", 16, 50_000m)));
        };
        game.QueryHandler = query =>
            query is GetCloudServersQuery
                ? Cloud(
                    2,
                    5,
                    [200_000m, 250_000m, 350_000m],
                    Server("first", "alpha", 16, 32, 100_000m),
                    Server("second", "beta", 256, null, null))
                : null;

        await alpha.UpgradeCommand.ExecuteAsync(null);

        var upgrade = Assert.IsType<UpgradeCloudServerCommand>(Assert.Single(sent).Command);
        Assert.Equal(Id("first"), upgrade.ServerId);
        Assert.Equal(Actor.Ui, sent[0].Actor);
        Assert.Equal("Upgraded cloud server alpha to 16 GB for $50,000.", viewModel.Status);
        Assert.Same(alpha, viewModel.Servers[0]);
        Assert.Equal("16 GB", alpha.RamDisplay);
    }

    [Fact]
    public async Task RenameDraftsAndItemIdentity_SurviveReorderRenameAndRefreshByServerId()
    {
        var game = new FakeGame();
        game.Publish(View(
            100_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("first", "alpha", 8),
                Server("second", "beta", 8))));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());

        var alpha = viewModel.Servers[0];
        var beta = viewModel.Servers[1];
        Assert.False(alpha.CanRename);
        Assert.False(alpha.RenameCommand.CanExecute(null));

        alpha.RenameDraft = "  alpha  ";
        Assert.False(alpha.CanRename);
        alpha.RenameDraft = "ALPHA";
        Assert.True(alpha.CanRename);
        Assert.True(alpha.RenameCommand.CanExecute(null));
        alpha.RenameDraft = "new-alpha";
        beta.RenameDraft = "beta";
        Assert.False(beta.CanRename);

        game.Publish(View(
            100_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("second", "aardvark", 8),
                Server("first", "alpha", 8))));
        Assert.Same(beta, viewModel.Servers[0]);
        Assert.Same(alpha, viewModel.Servers[1]);
        Assert.Equal("new-alpha", alpha.RenameDraft);

        game.Publish(View(
            100_000m,
            Cloud(
                2,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("first", "gamma", 8),
                Server("second", "aardvark", 8))));
        Assert.Same(alpha, viewModel.Servers[1]);
        Assert.Equal("gamma", alpha.Hostname);
        Assert.Equal("new-alpha", alpha.RenameDraft);
        Assert.True(alpha.CanRename);

        var sent = new List<(object Command, Actor Actor)>();
        game.SendHandler = (command, actor) =>
        {
            sent.Add((command, actor));
            return Task.FromResult<object?>(CommandResult<CloudServerResult>.Success(
                new CloudServerResult(Id("first"), "new-alpha", 8, 0m)));
        };
        game.QueryHandler = query =>
            query is GetCloudServersQuery
                ? Cloud(
                    2,
                    5,
                    [200_000m, 250_000m, 350_000m],
                    Server("second", "beta", 8),
                    Server("first", "new-alpha", 8))
                : null;

        await alpha.RenameCommand.ExecuteAsync(null);

        var rename = Assert.IsType<RenameCloudServerCommand>(Assert.Single(sent).Command);
        Assert.Equal(Id("first"), rename.ServerId);
        Assert.Equal("new-alpha", rename.NewHostname);
        Assert.Equal(Actor.Ui, sent[0].Actor);
        Assert.Equal("Renamed cloud server to new-alpha.", viewModel.Status);
        Assert.Same(alpha, viewModel.Servers[1]);
        Assert.Equal("new-alpha", alpha.Hostname);
        Assert.Equal("new-alpha", alpha.RenameDraft);
        Assert.False(alpha.CanRename);
    }

    [Fact]
    public async Task RenameCommand_Rejected_ReportsCoreMessageAndKeepsDraft()
    {
        var game = new FakeGame();
        game.Publish(View(
            100_000m,
            Cloud(1, 5, [200_000m, 250_000m, 350_000m], Server("first", "alpha", 8))));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        var item = Assert.Single(viewModel.Servers);
        item.RenameDraft = "home";
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<CloudServerResult>.Rejected(
            "cloud-hostname-duplicate",
            "Hostname 'home' is already in use."));

        await item.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Hostname 'home' is already in use.", viewModel.Status);
        Assert.Equal("alpha", item.Hostname);
        Assert.Equal("home", item.RenameDraft);
    }

    [Fact]
    public void RamTierSelection_KeepsUnchangedListAndFallsBackWhenListChanges()
    {
        var game = new FakeGame();
        game.Publish(View(100_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        var initialList = viewModel.RamTiers;
        viewModel.SelectedRamGb = 32;

        game.Publish(View(200_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        Assert.Same(initialList, viewModel.RamTiers);
        Assert.Equal(32, viewModel.SelectedRamGb);

        game.Publish(View(
            200_000m,
            new CloudServersQueryResult(0, 5, [8, 16], [100_000m, 150_000m], [])));
        Assert.Equal(new[] { 8, 16 }, viewModel.RamTiers);
        Assert.Equal(8, viewModel.SelectedRamGb);

        viewModel.SelectedRamGb = 16;
        var updatedList = viewModel.RamTiers;
        game.Publish(View(
            200_000m,
            new CloudServersQueryResult(0, 5, [8, 16], [200_000m, 250_000m], [])));
        Assert.Same(updatedList, viewModel.RamTiers);
        Assert.Equal(16, viewModel.SelectedRamGb);
    }

    [Fact]
    public async Task RefreshAsync_DiscardsStaleQueryResults()
    {
        var game = new FakeGame();
        game.Publish(View(100_000m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());

        var first = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new Queue<TaskCompletionSource<object?>>([first, second]);
        game.AsyncQueryHandler = (query, _) =>
        {
            Assert.IsType<GetCloudServersQuery>(query);
            return pending.Dequeue().Task;
        };

        var firstRefresh = viewModel.RefreshAsync(TestCancellation);
        var secondRefresh = viewModel.RefreshAsync(TestCancellation);
        second.SetResult(Cloud(
            1,
            5,
            [200_000m, 250_000m, 350_000m],
            Server("second", "newer", 8)));
        await secondRefresh;
        Assert.Equal(["newer"], viewModel.Servers.Select(item => item.Hostname));

        first.SetResult(Cloud(
            1,
            5,
            [200_000m, 250_000m, 350_000m],
            Server("first", "older", 8)));
        await firstRefresh;
        Assert.Equal(["newer"], viewModel.Servers.Select(item => item.Hostname));

        var third = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.AsyncQueryHandler = (_, _) => third.Task;
        var thirdRefresh = viewModel.RefreshAsync(TestCancellation);
        var never = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        game.AsyncQueryHandler = (_, _) => never.Task;
        game.Publish(View(
            100_000m,
            Cloud(
                1,
                5,
                [200_000m, 250_000m, 350_000m],
                Server("view", "from-view", 8))));
        third.SetResult(Cloud(
            1,
            5,
            [200_000m, 250_000m, 350_000m],
            Server("query", "stale-after-view", 8)));
        await thirdRefresh;
        Assert.Equal(["from-view"], viewModel.Servers.Select(item => item.Hostname));
    }

    [Fact]
    public async Task SessionReplacement_ReplacesListAndQueriesActiveRuntime()
    {
        var first = new FakeGame();
        first.Publish(View(
            100_000m,
            Cloud(1, 5, [200_000m, 250_000m, 350_000m], Server("first", "first-cloud", 8))));
        var second = new FakeGame();
        second.Publish(View(
            250_000m,
            Cloud(1, 5, [200_000m, 250_000m, 350_000m], Server("second", "second-cloud", 16))));
        using var session = new GameSession(first);
        using var viewModel = new CloudServersViewModel(session, new ImmediateDispatcher());

        Assert.Equal(["first-cloud"], viewModel.Servers.Select(item => item.Hostname));
        Assert.Equal("$100,000.00", viewModel.MoneyDisplay);

        session.Replace(second);

        Assert.Equal(["second-cloud"], viewModel.Servers.Select(item => item.Hostname));
        Assert.Equal("$250,000.00", viewModel.MoneyDisplay);
        var firstItem = viewModel.Servers[0];

        first.QueryHandler = _ => throw new InvalidOperationException("Stale runtime was queried.");
        second.QueryHandler = query =>
            query is GetCloudServersQuery
                ? Cloud(
                    1,
                    5,
                    [200_000m, 250_000m, 350_000m],
                    Server("second", "refreshed", 16))
                : null;
        await viewModel.RefreshAsync(TestCancellation);

        Assert.Same(firstItem, Assert.Single(viewModel.Servers));
        Assert.Equal("refreshed", viewModel.Servers[0].Hostname);
    }

    [Fact]
    public void EmptyReplacementView_ClearsListOnPrestigeOrLoad()
    {
        var game = new FakeGame();
        game.Publish(View(
            100_000m,
            Cloud(2, 5, [300_000m, 350_000m, 450_000m], Server("a", "a", 8), Server("b", "b", 8))));
        using var viewModel = new CloudServersViewModel(game, new ImmediateDispatcher());
        Assert.Equal(2, viewModel.Servers.Count);

        game.Publish(View(0m, Cloud(0, 5, [100_000m, 150_000m, 250_000m])));

        Assert.Empty(viewModel.Servers);
        Assert.Equal("0/5", viewModel.ServerCountDisplay);
        Assert.Equal("$0.00", viewModel.MoneyDisplay);
    }
}
