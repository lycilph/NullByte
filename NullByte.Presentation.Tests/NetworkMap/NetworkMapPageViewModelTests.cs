using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.NetworkMap;

public sealed class NetworkMapPageViewModelTests
{
    private static NetworkMapNodeViewModel Node(NetworkMapPageViewModel viewModel, string hostname) =>
        viewModel.AllServers.Single(node => node.Hostname == hostname);

    private static string[] VisibleNames(NetworkMapPageViewModel viewModel) =>
        viewModel.VisibleServers.Select(node => node.Hostname).ToArray();

    private static void Select(NetworkMapPageViewModel viewModel, string hostname) =>
        viewModel.SelectServerCommand.Execute(Node(viewModel, hostname));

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
    public async Task ActivateAsync_LoadsTopologyDerivesHopsPathsNeighboursAndPorts()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();

        await page.ActivateAsync();

        Assert.Equal(8, page.AllServers.Count);
        Assert.Equal(8, page.VisibleServers.Count);
        Assert.True(page.HasServers);
        Assert.Equal("8 discovered · 3 rooted · 3 backdoored", page.CountsText);
        Assert.Equal("n00dles", page.SelectedServer?.Hostname);
        Assert.Equal("n00dles", page.InspectorServer?.Hostname);

        var meridian = Node(page, "meridian-bank");
        Assert.Equal(2, meridian.HopsFromCurrent);
        Assert.Equal(["n00dles", "foodnstuff", "meridian-bank"], meridian.PathFromCurrent.Select(node => node.Hostname));

        var archive = Node(page, "archive-zero");
        Assert.Null(archive.HopsFromCurrent);
        Assert.Empty(archive.PathFromCurrent);
        Assert.True(archive.IsInTray);
        Assert.True(archive.HasBackdoor);

        Assert.Equal(["foodnstuff", "home", "joesguns"], Node(page, "n00dles").Neighbours.Select(node => node.Hostname));
        Assert.Equal("●○○", Node(page, "foodnstuff").PipsText);
        Assert.Equal("1/3", Node(page, "foodnstuff").PortsDisplay);
        Assert.False(Node(page, "datavault").IsPortsReady);
        Assert.True(Node(page, "home").IsPortsReady);
        Assert.Equal(string.Empty, Node(page, "datavault").PipsText);
        Assert.Equal("—", Node(page, "datavault").PortsDisplay);
        Assert.True(Node(page, "home").IsHome);
        Assert.False(Node(page, "n00dles").IsHome);
    }

    [Fact]
    public async Task ClearSelection_InspectorShowsCurrentServer()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "meridian-bank");

        page.ClearSelectionCommand.Execute(null);

        Assert.Null(page.SelectedServer);
        Assert.Equal("n00dles", page.InspectorServer?.Hostname);
        Assert.False(page.ShowInspectorPlaceholder);
    }

    [Fact]
    public async Task SearchFiltersAndSort_ProjectVisibleServersOnly()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        page.SearchText = "MERID";
        Assert.Equal(["meridian-bank"], VisibleNames(page));
        Assert.Equal(8, page.AllServers.Count);
        Assert.Equal("Showing 1 of 8", page.VisibleCountText);

        page.SearchText = string.Empty;
        page.FilterRoot = true;
        page.FilterBackdoor = true;
        Assert.Equal(["meridian-bank"], VisibleNames(page));
        page.SearchText = "zzz";
        Assert.Empty(VisibleNames(page));
        Assert.True(page.ShowZeroMatchState);
        Assert.False(page.ShowInspectorPlaceholder);
        page.ShowListCommand.Execute(null);
        Assert.True(page.ShowInspectorPlaceholder);
        page.ShowGraphCommand.Execute(null);

        page.ClearAllFiltersCommand.Execute(null);
        Assert.Equal(8, page.VisibleServers.Count);
        page.SortIndex = (int)NetworkMapSortMode.Name;
        Assert.Equal(NetworkMapSortMode.Name, page.SortMode);
        Assert.Equal(
            ["archive-zero", "datavault", "foodnstuff", "home", "joesguns", "meridian-bank", "n00dles", "sigma-cosmetics"],
            VisibleNames(page));
    }

    [Fact]
    public async Task Filters_EnabledTogether_ApplyAndSemantics()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        page.FilterReachable = true;
        page.FilterRoot = true;
        page.FilterBackdoor = true;
        page.FilterPortsReady = true;

        Assert.Equal(["meridian-bank"], VisibleNames(page));
    }

    [Fact]
    public async Task ShowListAndGraph_PreserveSelectionSearchFiltersAndSort()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "meridian-bank");
        page.SearchText = "meridian";
        page.FilterRoot = true;
        page.SortIndex = (int)NetworkMapSortMode.Name;

        page.ShowListCommand.Execute(null);

        Assert.True(page.IsListView);
        Assert.Equal("meridian-bank", page.SelectedServer?.Hostname);
        Assert.Equal("meridian", page.SearchText);
        Assert.True(page.FilterRoot);
        Assert.Equal(NetworkMapSortMode.Name, page.SortMode);
        Assert.Equal(["meridian-bank"], VisibleNames(page));

        page.ShowGraphCommand.Execute(null);
        Assert.False(page.IsListView);
        Assert.Equal("meridian-bank", page.SelectedServer?.Hostname);
        Assert.Equal("meridian", page.SearchText);
        Assert.True(page.FilterRoot);
    }

    [Fact]
    public async Task SelectServer_FilteredOut_ClearsSearchAndFiltersAndPreservesSort()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        page.SortIndex = (int)NetworkMapSortMode.Name;
        page.SearchText = "meridian";
        page.FilterRoot = true;

        Select(page, "foodnstuff");

        Assert.Equal("foodnstuff", page.SelectedServer?.Hostname);
        Assert.Equal(string.Empty, page.SearchText);
        Assert.False(page.FilterRoot);
        Assert.Equal(NetworkMapSortMode.Name, page.SortMode);
        Assert.Equal(8, page.VisibleServers.Count);
    }

    [Fact]
    public async Task SelectServer_NewHost_ClearsNewMarker()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        host.AddServer("newhost", ["foodnstuff"]);
        host.Game.Emit(new ServersDiscovered(["newhost"]));
        await WaitUntilAsync(() => page.AllServers.Any(node => node.Hostname == "newhost"));

        var newHost = Node(page, "newhost");
        Assert.True(newHost.IsNew);
        Assert.False(Node(page, "meridian-bank").IsNew);

        Select(page, "newhost");

        Assert.False(newHost.IsNew);
    }

    [Fact]
    public async Task Deactivate_DropsQueuedLoadAndStopsRefreshing()
    {
        using var host = new NetworkMapTestHost();
        var dispatcher = new QueuedDispatcher();
        var page = host.CreatePage(dispatcher);

        await page.ActivateAsync();
        Assert.Equal(1, host.OverviewQueryCount);
        page.Deactivate();
        dispatcher.RunAll();

        Assert.Empty(page.AllServers);
        Assert.False(page.IsActive);

        var queriesAfterDeactivate = host.OverviewQueryCount;
        host.Game.Emit(new ServersDiscovered(["newhost"]));
        dispatcher.RunAll();
        Assert.Equal(queriesAfterDeactivate, host.OverviewQueryCount);
        page.Dispose();
    }

    [Fact]
    public async Task ViewChange_CurrentServerOrDiscovery_ReloadsMap()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        var queriesBefore = host.OverviewQueryCount;

        host.SetCurrent("joesguns");
        await WaitUntilAsync(() => Node(page, "joesguns").IsCurrent);

        Assert.True(host.OverviewQueryCount > queriesBefore);
        Assert.True(Node(page, "joesguns").IsCurrent);
        Assert.Equal(0, Node(page, "joesguns").HopsFromCurrent);
    }

    [Fact]
    public async Task NetworkEvents_RefreshOverview()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        GameEvent[] events =
        [
            new ServersDiscovered(["x"]),
            new ServerConnected("n00dles", "home"),
            new RootAccessGranted("n00dles"),
            new BackdoorCompleted(1, "n00dles"),
            new ServerPortOpened("foodnstuff", ServerPort.Ssh, 1, 3),
            new AnalyzeCompleted(1, new AnalyzeResult("n00dles", true, false, 0, [], 0m, 0m, 0d, 0d, 0, 0d, 0d, 0d)),
        ];

        foreach (var gameEvent in events)
        {
            var before = host.OverviewQueryCount;
            host.Game.Emit(gameEvent);
            await WaitUntilAsync(() => host.OverviewQueryCount > before);
        }
    }

    [Fact]
    public async Task RuntimeReplacement_ClearsStateAndReloadsFromNewRuntime()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "meridian-bank");
        page.SearchText = "meridian";
        page.FilterRoot = true;
        page.SortIndex = (int)NetworkMapSortMode.Name;
        page.ShowListCommand.Execute(null);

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
                        RequiredPortCount: 1,
                        CanConnect: false)])
                : throw new NotSupportedException(query.GetType().Name)
        };
        replacement.Publish(FakeGame.CreateView(
            player: new PlayerView(0m, "fresh", "fresh", string.Empty, 1, 0d, DiscoveredServerCount: 1),
            unlocked: [UnlockIds.NetworkMapTool, UnlockIds.NetworkConnect]));
        host.Session.Replace(replacement);

        await WaitUntilAsync(() => page.AllServers.Count == 1 && page.AllServers[0].Hostname == "fresh");

        Assert.Single(page.AllServers);
        Assert.Equal("fresh", page.SelectedServer?.Hostname);
        Assert.Equal(string.Empty, page.SearchText);
        Assert.False(page.FilterRoot);
        Assert.Equal(0, page.SortIndex);
        Assert.False(page.IsListView);
        Assert.NotNull(page.StatusText);
    }

    [Fact]
    public async Task ZeroDiscovered_ShowsEmptyStateAndClearsMap()
    {
        using var host = new NetworkMapTestHost(servers: [], currentServer: "home", homeServer: "home");
        using var page = host.CreatePage();

        await page.ActivateAsync();

        Assert.False(page.HasServers);
        Assert.True(page.ShowZeroDiscoveredState);
        Assert.Empty(page.AllServers);
        Assert.Contains("No servers have been discovered", page.StatusText);
        Assert.False(page.ShowZeroMatchState);
    }

    [Fact]
    public async Task Camera_FirstLoadFits_ManualMoveDefersDiscoveryFit_FitRequestResets()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Assert.True(page.FitRequest >= 1);
        Assert.False(page.IsCameraTouched);
        Assert.False(page.ShowNewHosts);
        var fitBefore = page.FitRequest;

        page.ViewportZoom = 0.5;
        Assert.True(page.IsCameraTouched);
        host.AddServer("newhost", ["foodnstuff"]);
        host.Game.Emit(new ServersDiscovered(["newhost"]));
        await WaitUntilAsync(() => page.NewHostCount == 1);

        Assert.Equal(fitBefore, page.FitRequest);
        Assert.True(page.ShowNewHosts);

        page.RequestFitCommand.Execute(null);

        Assert.False(page.IsCameraTouched);
        Assert.Equal(0, page.NewHostCount);
        Assert.True(page.FitRequest > fitBefore);
    }

    [Fact]
    public async Task Camera_UntouchedDiscovery_RefitsAutomatically()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        var fitBefore = page.FitRequest;

        host.AddServer("newhost", ["foodnstuff"]);
        host.Game.Emit(new ServersDiscovered(["newhost"]));

        await WaitUntilAsync(() => page.FitRequest > fitBefore);
        Assert.Equal(0, page.NewHostCount);
    }

    [Fact]
    public async Task Camera_ProgrammaticMove_DoesNotMarkTouched()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        page.BeginCameraMove();
        page.ViewportLocation = new NetworkMapPoint(25, 40);
        page.ViewportZoom = 0.75;
        page.EndCameraMove();

        Assert.False(page.IsCameraTouched);

        page.ZoomInCommand.Execute(null);
        Assert.True(page.IsCameraTouched);
    }

    [Fact]
    public async Task KeyboardTraversal_MovesOverAdjacentNodesAndKeepsSelectionWithoutNeighbour()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Assert.True(page.TrySelectNeighbourByKeyboard(NetworkMapDirection.Right));
        Assert.Equal("foodnstuff", page.SelectedServer?.Hostname);

        Assert.True(page.TrySelectNeighbourByKeyboard(NetworkMapDirection.Left));
        Assert.Equal("n00dles", page.SelectedServer?.Hostname);

        Assert.True(page.TrySelectNeighbourByKeyboard(NetworkMapDirection.Up));
        Assert.Equal("joesguns", page.SelectedServer?.Hostname);

        Select(page, "joesguns");
        Assert.False(page.TrySelectNeighbourByKeyboard(NetworkMapDirection.Up));
        Assert.Equal("joesguns", page.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task MiniMap_ContainsEveryServerAndEdgeWithinBounds()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Assert.Equal(8, page.MiniMapNodes.Count);
        Assert.Equal(page.Connections.Count, page.MiniMapEdges.Count);
        Assert.All(page.MiniMapNodes, mini =>
        {
            Assert.True(mini.DotLeft >= 0);
            Assert.True(mini.DotTop >= 0);
            Assert.True(mini.DotTop <= page.MiniMapHeight);
        });
        Assert.True(
            page.MiniMapNodes.Single(mini => mini.Source.Hostname == "archive-zero").DotTop
            > page.MiniMapNodes.Single(mini => mini.Source.Hostname == "meridian-bank").DotTop);
    }

    [Fact]
    public async Task SearchNoMatch_TracksGraphAndListStates()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        page.SearchText = "zzz-no-match";
        Assert.True(page.SearchNoMatch);
        page.ShowListCommand.Execute(null);
        Assert.False(page.SearchNoMatch);
        Assert.True(page.ShowZeroMatchState);
        Assert.True(page.ShowInspectorPlaceholder);

        page.ShowGraphCommand.Execute(null);
        Assert.True(page.SearchNoMatch);
        Assert.True(page.ShowZeroMatchState);
        Assert.False(page.ShowInspectorPlaceholder);
    }

    [Fact]
    public async Task Layout_SecondLoadProducesSamePositionsAndCentresOnNode()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        var before = page.AllServers.ToDictionary(node => node.Hostname, node => (node.X, node.Y));

        host.PublishView();
        await Task.Yield();
        Assert.Equal(before, page.AllServers.ToDictionary(node => node.Hostname, node => (node.X, node.Y)));

        var food = Node(page, "foodnstuff");
        var request = page.CentreRequest;
        page.CentreOnNode(food);
        Assert.Equal(request + 1, page.CentreRequest);
        Assert.Equal(food.X + food.NodeWidth / 2, page.CentrePoint.X);
        Assert.Equal(food.Y + food.NodeHeight / 2, page.CentrePoint.Y);
        Assert.Same(food, page.CentreNode);
    }
}
