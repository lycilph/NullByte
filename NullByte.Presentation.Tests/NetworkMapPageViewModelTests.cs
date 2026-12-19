using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;
using System.Reactive.Subjects;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class NetworkMapPageViewModelTests
{
    [Fact]
    public async Task Constructor_WithoutActivation_DoesNotQueryTheGame()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        using var viewModel = new NetworkMapPageViewModel(session);

        Assert.Equal(0, game.TotalQueryCount);
        Assert.Empty(viewModel.AllServers);
        Assert.Empty(viewModel.VisibleServers);
    }

    [Fact]
    public async Task ReturnToPreviousPage_RaisesReturnRequested()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        using var viewModel = new NetworkMapPageViewModel(session);
        var raised = false;
        viewModel.ReturnRequested += () => raised = true;

        viewModel.ReturnToPreviousPageCommand.Execute(null);

        Assert.True(raised);
    }

    [Fact]
    public async Task RefreshAvailabilityAsync_ProgramOwned_QueriesOnlyTheProgramCatalog()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new NetworkMapPageViewModel(session);

        var refresh = viewModel.RefreshAvailabilityAsync();
        PumpDispatcher(dispatcher);
        var unlocked = await refresh;

        Assert.True(unlocked);
        Assert.True(viewModel.IsUnlocked);
        Assert.Equal(1, game.QueryCount<GetProgramCatalogQuery>());
        Assert.Equal(0, game.QueryCount<GetNetworkOverviewQuery>());
        Assert.Equal(0, game.QueryCount<GetPlayerProfileQuery>());
    }

    [Fact]
    public async Task Activate_LoadsMapAndStopsRefreshingAfterDeactivation()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new NetworkMapPageViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        Assert.Equal(8, viewModel.AllServers.Count);
        Assert.Contains(viewModel.AllServers, server => server.Hostname == "home");
        var overviewQueriesAfterLoad = game.QueryCount<GetNetworkOverviewQuery>();
        Assert.True(overviewQueriesAfterLoad >= 1);

        viewModel.Deactivate();
        game.PublishLocationChanged();
        PumpDispatcher(dispatcher);

        Assert.Equal(overviewQueriesAfterLoad, game.QueryCount<GetNetworkOverviewQuery>());
    }

    [Fact]
    public async Task Activate_WithStandardNetwork_DerivesHopsPathsAndNeighbours()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        var meridian = Node(viewModel, "meridian-bank");
        Assert.Equal(2, meridian.HopsFromCurrent);
        Assert.Equal(["n00dles", "foodnstuff", "meridian-bank"], meridian.PathFromCurrent.Select(node => node.Hostname));

        var archive = Node(viewModel, "archive-zero");
        Assert.Null(archive.HopsFromCurrent);
        Assert.Empty(archive.PathFromCurrent);

        Assert.Equal(
            ["foodnstuff", "home", "joesguns"],
            Node(viewModel, "n00dles").Neighbours.Select(node => node.Hostname));

        Assert.Equal(0, Node(viewModel, "n00dles").HopsFromCurrent);
        Assert.False(Node(viewModel, "datavault").IsPortsReady);
        Assert.True(Node(viewModel, "home").IsPortsReady);
        Assert.Equal("●○○", Node(viewModel, "foodnstuff").PipsText);
        Assert.Equal("1/3", Node(viewModel, "foodnstuff").PortsDisplay);
        Assert.Equal(string.Empty, Node(viewModel, "datavault").PipsText);
        Assert.Equal("—", Node(viewModel, "datavault").PortsDisplay);
    }

    [Fact]
    public async Task Activate_WithAsymmetricLinks_SymmetrisedAdjacencyStillConnects()
    {
        await using var loaded = LoadedMap.Load(new FakeGame(asymmetric: true));

        Assert.Equal(2, Node(loaded.ViewModel, "meridian-bank").HopsFromCurrent);
    }

    [Fact]
    public async Task Activate_DefaultsSelectionToCurrentServer()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Assert.Equal("n00dles", viewModel.SelectedServer?.Hostname);
        Assert.Equal("n00dles", viewModel.InspectorServer?.Hostname);
        Assert.False(viewModel.CanConnect);
        Assert.Contains("already here", viewModel.ConnectReason);
    }

    [Fact]
    public async Task SearchText_MatchingHostname_FiltersVisibleServersOnly()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.SearchText = "MERID";

        Assert.Equal(["meridian-bank"], VisibleNames(viewModel));
        Assert.Equal(8, viewModel.AllServers.Count);

        viewModel.SearchText = string.Empty;
        Assert.Equal(8, viewModel.VisibleServers.Count);
    }

    [Fact]
    public async Task Filters_EnabledTogether_ApplyAndSemantics()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.FilterRoot = true;
        viewModel.FilterBackdoor = true;
        viewModel.FilterPortsReady = true;
        viewModel.FilterReachable = true;

        Assert.Equal(["n00dles"], VisibleNames(viewModel));
    }

    [Fact]
    public async Task FilterPortsReady_ZeroRequiredPortServer_IsNotReady()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.FilterPortsReady = true;

        Assert.DoesNotContain("datavault", VisibleNames(viewModel));
        Assert.DoesNotContain("archive-zero", VisibleNames(viewModel));
        Assert.Contains("home", VisibleNames(viewModel));
        Assert.Contains("n00dles", VisibleNames(viewModel));
        Assert.Contains("joesguns", VisibleNames(viewModel));
    }

    [Fact]
    public async Task SortMode_Distance_OrdersByHopsThenNameWithUnreachableLast()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());

        Assert.Equal(
            ["n00dles", "foodnstuff", "home", "joesguns", "datavault", "meridian-bank", "sigma-cosmetics", "archive-zero"],
            VisibleNames(loaded.ViewModel));
    }

    [Fact]
    public async Task SortMode_Name_OrdersAlphabetically()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.SortIndex = (int)NetworkMapSortMode.Name;

        Assert.Equal(
            ["archive-zero", "datavault", "foodnstuff", "home", "joesguns", "meridian-bank", "n00dles", "sigma-cosmetics"],
            VisibleNames(viewModel));
    }

    [Fact]
    public async Task SortMode_MostNeighbours_OrdersByNeighbourCountDescending()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.SortIndex = (int)NetworkMapSortMode.MostNeighbours;

        Assert.Equal("foodnstuff", viewModel.VisibleServers[0].Hostname);
        Assert.Equal("n00dles", viewModel.VisibleServers[1].Hostname);
        Assert.Equal("archive-zero", viewModel.VisibleServers[^1].Hostname);
    }

    [Fact]
    public async Task ShowList_PreservesSelectionSearchAndFilters()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        Select(viewModel, "meridian-bank");
        viewModel.SearchText = "meridian";
        viewModel.FilterRoot = true;

        viewModel.ShowListCommand.Execute(null);

        Assert.True(viewModel.IsListView);
        Assert.Equal("meridian-bank", viewModel.SelectedServer?.Hostname);
        Assert.Equal("meridian", viewModel.SearchText);
        Assert.True(viewModel.FilterRoot);
        Assert.Equal(["meridian-bank"], VisibleNames(viewModel));

        viewModel.ShowGraphCommand.Execute(null);

        Assert.False(viewModel.IsListView);
        Assert.Equal("meridian-bank", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task SelectServer_WhenFilteredOut_ClearsSearchAndFiltersButKeepsSort()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        viewModel.SortIndex = (int)NetworkMapSortMode.Name;
        viewModel.SearchText = "home";
        viewModel.FilterRoot = true;
        Assert.Equal(["home"], VisibleNames(viewModel));

        Select(viewModel, "sigma-cosmetics");

        Assert.Equal(string.Empty, viewModel.SearchText);
        Assert.False(viewModel.FilterRoot);
        Assert.False(viewModel.FilterReachable);
        Assert.False(viewModel.FilterBackdoor);
        Assert.False(viewModel.FilterPortsReady);
        Assert.Equal(NetworkMapSortMode.Name, viewModel.SortMode);
        Assert.Equal("sigma-cosmetics", viewModel.SelectedServer?.Hostname);
        Assert.Equal("archive-zero", viewModel.VisibleServers[0].Hostname);
    }

    [Fact]
    public async Task ClearSelection_InspectorShowsCurrentServer()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        Select(viewModel, "meridian-bank");

        viewModel.ClearSelectionCommand.Execute(null);

        Assert.Null(viewModel.SelectedServer);
        Assert.Equal("n00dles", viewModel.InspectorServer?.Hostname);
        Assert.False(viewModel.ShowInspectorPlaceholder);
    }

    [Fact]
    public async Task ConnectEligibility_AdjacentServer_CanConnectWithReason()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Select(viewModel, "foodnstuff");

        Assert.True(viewModel.CanConnect);
        Assert.Contains("Adjacent to n00dles", viewModel.ConnectReason);
    }

    [Fact]
    public async Task ConnectEligibility_BackdooredTwoHopServer_CanConnect()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Select(viewModel, "sigma-cosmetics");

        Assert.True(viewModel.CanConnect);
        Assert.Contains("backdoor", viewModel.ConnectReason);
    }

    [Fact]
    public async Task ConnectEligibility_UnreachableBackdooredServer_CanConnect()
    {
        await using var loaded = LoadedMap.Load(new FakeGame(archiveBackdoor: true));
        var viewModel = loaded.ViewModel;

        Select(viewModel, "archive-zero");

        Assert.True(viewModel.CanConnect);
    }

    [Fact]
    public async Task ConnectEligibility_TwoHopWithoutBackdoor_ExplainsNextHop()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Select(viewModel, "meridian-bank");

        Assert.False(viewModel.CanConnect);
        Assert.Contains("travel via foodnstuff first", viewModel.ConnectReason);
    }

    [Fact]
    public async Task ConnectEligibility_UnreachableWithoutBackdoor_ExplainsNoPath()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Select(viewModel, "archive-zero");

        Assert.False(viewModel.CanConnect);
        Assert.Contains("No discovered path", viewModel.ConnectReason);
    }

    [Fact]
    public async Task ConnectToSelected_SubmitsConnectCommandWithUiActor()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        Select(viewModel, "foodnstuff");

        viewModel.ConnectToSelectedCommand.Execute(null);
        PumpDispatcher(loaded.Dispatcher);
        PumpDispatcher(loaded.Dispatcher);

        var submitted = Assert.Single(game.SubmittedCommands);
        var command = Assert.IsType<ConnectCommand>(submitted.Command);
        Assert.Equal("foodnstuff", command.Hostname);
        Assert.Equal(ActorKind.Ui, submitted.Actor.Kind);
        Assert.Contains("Connected to foodnstuff", viewModel.Status);
    }

    [Fact]
    public async Task ConnectToSelected_WhenCoreRejects_ShowsRejectionMessage()
    {
        var game = new FakeGame
        {
            ConnectResponder = _ => CommandResult<ConnectResult>.Rejected(
                "server-not-adjacent", "Server 'foodnstuff' is not directly connected to the current server."),
        };
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        Select(viewModel, "foodnstuff");

        viewModel.ConnectToSelectedCommand.Execute(null);
        PumpDispatcher(loaded.Dispatcher);
        PumpDispatcher(loaded.Dispatcher);

        Assert.Contains("not directly connected", viewModel.Status);
    }

    [Fact]
    public async Task Activate_LocationChange_RecomputesHopsAndEligibilityKeepsSelection()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        Select(viewModel, "meridian-bank");
        Assert.False(viewModel.CanConnect);

        game.SetCurrentServer("joesguns");
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => Node(viewModel, "meridian-bank").HopsFromCurrent == 1);

        Assert.Equal("meridian-bank", viewModel.SelectedServer?.Hostname);
        Assert.Equal(1, Node(viewModel, "meridian-bank").HopsFromCurrent);
        Assert.True(viewModel.CanConnect);
    }

    [Fact]
    public async Task Refresh_WithNewServer_MarksItNewUntilSelected()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;

        game.AddServer("newhost", ["sigma-cosmetics"]);
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => viewModel.AllServers.Any(node => node.Hostname == "newhost"));

        var newHost = Node(viewModel, "newhost");
        Assert.True(newHost.IsNew);
        Assert.False(Node(viewModel, "meridian-bank").IsNew);

        Select(viewModel, "newhost");
        Assert.False(newHost.IsNew);
    }

    [Fact]
    public async Task Refresh_SecondLoad_PreservesPreviousServerOrder()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        var before = viewModel.AllServers.Select(node => node.Hostname).ToArray();
        var queriesBefore = game.QueryCount<GetNetworkOverviewQuery>();

        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => game.QueryCount<GetNetworkOverviewQuery>() > queriesBefore);

        Assert.Equal(before, viewModel.AllServers.Select(node => node.Hostname));
    }

    [Fact]
    public async Task Locked_WhenProgramNotOwned_ShowsLockedStateAndNoServers()
    {
        await using var loaded = LoadedMap.Load(new FakeGame(programOwned: false));
        var viewModel = loaded.ViewModel;

        Assert.False(viewModel.IsUnlocked);
        Assert.Empty(viewModel.AllServers);
        Assert.Contains("Purchase Network Map Software", viewModel.Status);
    }

    [Fact]
    public async Task Empty_WhenNoServersDiscovered_ShowsEmptyState()
    {
        var game = new FakeGame();
        game.SetServers([]);
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;

        Assert.False(viewModel.HasServers);
        Assert.Empty(viewModel.AllServers);
        Assert.Contains("No servers have been discovered", viewModel.Status);
    }

    [Fact]
    public async Task SearchText_WithNoMatches_KeepsAllServersButNoVisibleServers()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.SearchText = "zzz-no-match";

        Assert.Empty(viewModel.VisibleServers);
        Assert.Equal(8, viewModel.AllServers.Count);
        Assert.False(viewModel.HasVisibleServers);
        Assert.Equal("Showing 0 of 8", viewModel.VisibleCountText);
    }

    [Fact]
    public async Task Selection_DimsNodesOffTheShortestPath()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Select(viewModel, "meridian-bank");

        Assert.False(Node(viewModel, "meridian-bank").IsDimmed);
        Assert.False(Node(viewModel, "foodnstuff").IsDimmed);
        Assert.False(Node(viewModel, "n00dles").IsDimmed);
        Assert.True(Node(viewModel, "joesguns").IsDimmed);
        Assert.True(Node(viewModel, "archive-zero").IsDimmed);
    }

    [Fact]
    public async Task Activate_LayersServersByDistanceFromHome()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Assert.True(Node(viewModel, "home").X < Node(viewModel, "n00dles").X);
        Assert.True(Node(viewModel, "n00dles").X < Node(viewModel, "foodnstuff").X);
        Assert.True(Node(viewModel, "foodnstuff").X < Node(viewModel, "meridian-bank").X);
        Assert.Equal(0, Node(viewModel, "home").LayerIndex);
        Assert.Equal(1, Node(viewModel, "n00dles").LayerIndex);
        Assert.Equal(2, Node(viewModel, "foodnstuff").LayerIndex);
        Assert.Equal(3, Node(viewModel, "meridian-bank").LayerIndex);
    }

    [Fact]
    public async Task Layout_UnreachableServer_GoesToTrayBelowLayers()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        var archive = Node(viewModel, "archive-zero");
        Assert.True(archive.IsInTray);
        Assert.True(archive.Y > Node(viewModel, "meridian-bank").Y);
        Assert.True(Assert.Single(viewModel.Decorators).IsVisible);
    }

    [Fact]
    public async Task Layout_TrayServers_LinkToEachOther()
    {
        var game = new FakeGame();
        game.AddServer("archive-two", ["archive-zero"]);
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;

        Assert.True(Node(viewModel, "archive-two").IsInTray);
        var pair = new HashSet<Guid> { Node(viewModel, "archive-zero").Id, Node(viewModel, "archive-two").Id };
        Assert.Contains(viewModel.Connections, connection =>
            pair.SetEquals([connection.FromId, connection.ToId]));
    }

    [Fact]
    public async Task Layout_IdenticalSecondLoad_ProducesSamePositions()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        var before = viewModel.AllServers.ToDictionary(node => node.Hostname, node => (node.X, node.Y));
        var queriesBefore = game.QueryCount<GetNetworkOverviewQuery>();

        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => game.QueryCount<GetNetworkOverviewQuery>() > queriesBefore);

        Assert.Equal(before, viewModel.AllServers.ToDictionary(node => node.Hostname, node => (node.X, node.Y)));
    }

    [Fact]
    public async Task Layout_NewServer_DoesNotReorderExistingLayerMembers()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        var before = viewModel.AllServers
            .Where(node => node.LayerIndex == 2)
            .OrderBy(node => node.Y)
            .Select(node => node.Hostname)
            .ToArray();

        game.AddServer("newhost", ["foodnstuff"]);
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => viewModel.AllServers.Any(node => node.Hostname == "newhost"));

        var after = viewModel.AllServers
            .Where(node => node.LayerIndex == 2)
            .OrderBy(node => node.Y)
            .Select(node => node.Hostname)
            .ToArray();
        Assert.Equal(before, after);
        Assert.True(Node(viewModel, "newhost").X > Node(viewModel, "foodnstuff").X);
    }

    [Fact]
    public async Task Decorator_HiddenWhenAllServersReachableFromHome()
    {
        var game = new FakeGame();
        game.SetServers(game.ServersData.Select(server => server.Hostname == "archive-zero"
            ? server with { ConnectedDiscoveredServerIds = ImmutableArray.Create(game.IdFor("sigma-cosmetics")) }
            : server));
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;

        Assert.False(Node(viewModel, "archive-zero").IsInTray);
        Assert.False(Assert.Single(viewModel.Decorators).IsVisible);
    }

    [Fact]
    public async Task Camera_FirstLoadRequestsFitWithoutTouching()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Assert.True(viewModel.FitRequest >= 1);
        Assert.False(viewModel.IsCameraTouched);
        Assert.False(viewModel.ShowNewHosts);
    }

    [Fact]
    public async Task Camera_ManualViewportChange_MarksTouchedAndDefersFitOnDiscovery()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        var fitBefore = viewModel.FitRequest;

        viewModel.ViewportZoom = 0.5;
        Assert.True(viewModel.IsCameraTouched);

        game.AddServer("newhost", ["sigma-cosmetics"]);
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => viewModel.NewHostCount == 1);

        Assert.Equal(fitBefore, viewModel.FitRequest);
        Assert.Equal(1, viewModel.NewHostCount);
        Assert.True(viewModel.ShowNewHosts);
    }

    [Fact]
    public async Task Camera_UntouchedDiscovery_RefitsAutomatically()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        var fitBefore = viewModel.FitRequest;

        game.AddServer("newhost", ["sigma-cosmetics"]);
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => viewModel.FitRequest > fitBefore);

        Assert.True(viewModel.FitRequest > fitBefore);
        Assert.Equal(0, viewModel.NewHostCount);
    }

    [Fact]
    public async Task Camera_RequestFit_ResetsTouchedAndPendingHosts()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;
        viewModel.ViewportLocation = new Point(50, 50);
        game.AddServer("newhost", ["sigma-cosmetics"]);
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => viewModel.NewHostCount == 1);
        var fitBefore = viewModel.FitRequest;

        viewModel.RequestFitCommand.Execute(null);

        Assert.False(viewModel.IsCameraTouched);
        Assert.Equal(0, viewModel.NewHostCount);
        Assert.True(viewModel.FitRequest > fitBefore);
    }

    [Fact]
    public async Task Camera_ProgrammaticMove_DoesNotMarkTouched()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.BeginCameraMove();
        viewModel.ViewportLocation = new Point(25, 40);
        viewModel.ViewportZoom = 0.75;
        viewModel.EndCameraMove();

        Assert.False(viewModel.IsCameraTouched);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_RightFromCurrent_SelectsNextLayerNeighbour()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Right);

        Assert.True(moved);
        Assert.Equal("foodnstuff", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_LeftFromNextLayer_ReturnsToCurrent()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        Select(viewModel, "foodnstuff");

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Left);

        Assert.True(moved);
        Assert.Equal("n00dles", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_DownFromCurrent_SelectsNeighbourBelow()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Down);

        Assert.True(moved);
        Assert.Equal("joesguns", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_UpFromCurrent_SelectsNeighbourAbove()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Up);

        Assert.True(moved);
        Assert.Equal("foodnstuff", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_WithoutNeighbourInDirection_KeepsSelection()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        Select(viewModel, "home");

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Down);

        Assert.False(moved);
        Assert.Equal("home", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task TrySelectNeighbourByKeyboard_WithFocusedReference_UsesFocusedNodeAsOrigin()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        viewModel.ClearSelectionCommand.Execute(null);

        var moved = viewModel.TrySelectNeighbourByKeyboard(Key.Right, Node(viewModel, "n00dles"));

        Assert.True(moved);
        Assert.Equal("foodnstuff", viewModel.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task MiniMap_AfterLoad_ContainsEveryServerWithinBounds()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Assert.Equal(8, viewModel.MiniMapNodes.Count);
        Assert.Equal(viewModel.Connections.Count, viewModel.MiniMapEdges.Count);
        Assert.All(viewModel.MiniMapNodes, mini =>
        {
            Assert.True(mini.DotLeft >= 0);
            Assert.True(mini.DotTop >= 0);
            Assert.True(mini.DotTop <= viewModel.MiniMapHeight);
        });

        var trayDot = viewModel.MiniMapNodes.Single(mini => mini.Source.Hostname == "archive-zero");
        var meridianDot = viewModel.MiniMapNodes.Single(mini => mini.Source.Hostname == "meridian-bank");
        Assert.True(trayDot.DotTop > meridianDot.DotTop);
    }

    [Fact]
    public async Task MiniMap_AfterLocationChange_KeepsEveryServer()
    {
        var game = new FakeGame();
        await using var loaded = LoadedMap.Load(game);
        var viewModel = loaded.ViewModel;

        game.SetCurrentServer("joesguns");
        game.PublishLocationChanged();
        LoadedMap.PumpUntil(loaded.Dispatcher, () => Node(viewModel, "joesguns").IsCurrent);

        Assert.Equal(8, viewModel.MiniMapNodes.Count);
        Assert.Equal(viewModel.Connections.Count, viewModel.MiniMapEdges.Count);
    }

    [Fact]
    public async Task CentreOnNode_SetsCentrePointAndIncrementsRequest()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        var food = Node(viewModel, "foodnstuff");
        var before = viewModel.CentreRequest;

        viewModel.CentreOnNode(food);

        Assert.Equal(before + 1, viewModel.CentreRequest);
        Assert.Equal(new Point(food.X + food.NodeWidth / 2, food.Y + food.NodeHeight / 2), viewModel.CentrePoint);
    }

    [Fact]
    public async Task SearchNoMatch_TracksWhetherAnyServerMatches()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.SearchText = "zzz-no-match";
        Assert.True(viewModel.SearchNoMatch);

        viewModel.SearchText = "home";
        Assert.False(viewModel.SearchNoMatch);

        viewModel.SearchText = string.Empty;
        Assert.False(viewModel.SearchNoMatch);
    }

    [Fact]
    public async Task ZoomCommands_MarkCameraTouched()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        viewModel.ZoomInCommand.Execute(null);
        Assert.True(viewModel.IsCameraTouched);

        await using var loadedAgain = LoadedMap.Load(new FakeGame());
        loadedAgain.ViewModel.ZoomOutCommand.Execute(null);
        Assert.True(loadedAgain.ViewModel.IsCameraTouched);
    }

    [Fact]
    public async Task SearchNoMatch_InListView_StaysFalse()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;
        viewModel.SearchText = "zzz-no-match";
        Assert.True(viewModel.SearchNoMatch);

        viewModel.ShowListCommand.Execute(null);
        Assert.False(viewModel.SearchNoMatch);

        viewModel.ShowGraphCommand.Execute(null);
        Assert.True(viewModel.SearchNoMatch);
    }

    [Fact]
    public async Task Activate_MarksAuthoredHomeServer()
    {
        await using var loaded = LoadedMap.Load(new FakeGame());
        var viewModel = loaded.ViewModel;

        Assert.True(Node(viewModel, "home").IsHome);
        Assert.False(Node(viewModel, "n00dles").IsHome);
        Assert.Contains("home server", Node(viewModel, "home").AutomationName);
        Assert.DoesNotContain("home server", Node(viewModel, "n00dles").AutomationName);
    }

    [Fact]
    public async Task Activate_WhenHomeServerNotDiscovered_MarksNoServerAsHome()
    {
        var game = new FakeGame();
        game.SetServers(game.ServersData.Where(server => server.Hostname != "home"));
        await using var loaded = LoadedMap.Load(game);

        Assert.All(loaded.ViewModel.AllServers, node => Assert.False(node.IsHome));
    }

    private static NetworkMapNodeViewModel Node(NetworkMapPageViewModel viewModel, string hostname) =>
        viewModel.AllServers.Single(node => node.Hostname == hostname);

    private static string[] VisibleNames(NetworkMapPageViewModel viewModel) =>
        viewModel.VisibleServers.Select(node => node.Hostname).ToArray();

    private static void Select(NetworkMapPageViewModel viewModel, string hostname) =>
        viewModel.SelectServerCommand.Execute(Node(viewModel, hostname));

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class LoadedMap : IAsyncDisposable
    {
        private LoadedMap(FakeGame game, GameSession session, NetworkMapPageViewModel viewModel, Dispatcher dispatcher)
        {
            Game = game;
            Session = session;
            ViewModel = viewModel;
            Dispatcher = dispatcher;
        }

        public FakeGame Game { get; }

        public GameSession Session { get; }

        public NetworkMapPageViewModel ViewModel { get; }

        public Dispatcher Dispatcher { get; }

        // Synchronous pumping on the current thread's dispatcher, mirroring the
        // original tests: the view model marshals load results through
        // Dispatcher.InvokeAsync, which only completes while a frame is pushed.
        // (An await between pumps can switch threads and deadlock the frame.)
        public static LoadedMap Load(FakeGame game)
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            var session = new GameSession(game);
            var viewModel = new NetworkMapPageViewModel(session);
            viewModel.Activate();
            Pump(dispatcher);
            return new LoadedMap(game, session, viewModel, dispatcher);
        }

        public static void Pump(Dispatcher dispatcher)
        {
            for (var attempt = 0; attempt < 8; attempt++)
                PumpDispatcher(dispatcher);
        }

        // The reload chain (event -> refresh -> queries -> dispatcher apply) can
        // straddle a fixed number of pumps when a continuation resumes
        // off-thread, so event-driven tests pump until the expected state is
        // observable instead of assuming a fixed pump count suffices.
        public static void PumpUntil(Dispatcher dispatcher, Func<bool> condition)
        {
            for (var attempt = 0; attempt < 200; attempt++)
            {
                if (condition()) return;
                PumpDispatcher(dispatcher);
                Thread.Yield();
            }
        }

        public async ValueTask DisposeAsync()
        {
            ViewModel.Dispose();
            await Session.DisposeAsync();
        }
    }

    private sealed class FakeGame : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();
        private readonly Subject<GameEvent> events = new();
        private readonly Dictionary<Type, int> queryCounts = [];
        private readonly Dictionary<string, Guid> ids = [];
        private Guid currentId;
        private GameDynamicView currentView = null!;

        public FakeGame(bool programOwned = true, bool archiveBackdoor = false, bool asymmetric = false)
        {
            ProgramOwned = programOwned;
            ServersData = StandardServers(archiveBackdoor, asymmetric).ToList();
            currentId = Ids["n00dles"];
            ServersData = WithConnectEligibility(ServersData);
            RefreshCurrentView();
        }

        public bool ProgramOwned { get; }

        public List<NetworkServerSummaryView> ServersData { get; private set; }

        public List<(NullByte.Core.GameRuntime.Commands.ICommand Command, Actor Actor)> SubmittedCommands { get; } = [];

        public Func<ConnectCommand, CommandResult<ConnectResult>>? ConnectResponder { get; set; }

        public int TotalQueryCount => queryCounts.Values.Sum();

        public GameDynamicView Current => currentView;

        public IObservable<GameDynamicView> Views => views;

        public IObservable<GameEvent> Events => events;

        public GameClock Clock { get; } = new();

        private Guid HomeId => IdOf("home");

        private Dictionary<string, Guid> Ids => ids;

        public int QueryCount<TQuery>() => queryCounts.GetValueOrDefault(typeof(TQuery));

        public void PublishLocationChanged() => events.OnNext(new PlayerLocationChangedEvent(
            1, ServersData.FirstOrDefault(server => server.Id == currentId)?.Hostname ?? "home", true));

        public void SetServers(IEnumerable<NetworkServerSummaryView> servers)
        {
            ServersData = WithConnectEligibility(servers);
            RefreshCurrentView();
        }

        public void SetCurrentServer(string hostname)
        {
            currentId = IdOf(hostname);
            ServersData = WithConnectEligibility(ServersData
                .Select(server => server with { IsCurrent = server.Id == currentId }));
            RefreshCurrentView();
        }

        public void AddServer(string hostname, IEnumerable<string> links)
        {
            ServersData.Add(Server(hostname, links));
            ServersData = WithConnectEligibility(ServersData);
            RefreshCurrentView();
        }

        public Guid IdFor(string hostname) => IdOf(hostname);

        /// <summary>Stands in for Core: a server can be connected to when it is not the current one and is either backdoored or linked to it.</summary>
        private List<NetworkServerSummaryView> WithConnectEligibility(IEnumerable<NetworkServerSummaryView> servers)
        {
            var list = servers.ToList();
            var current = list.FirstOrDefault(server => server.Id == currentId);
            return list
                .Select(server => server with
                {
                    CanConnect = current is not null
                        && server.Id != currentId
                        && (server.HasBackdoor
                            || current.ConnectedDiscoveredServerIds.Contains(server.Id)
                            || server.ConnectedDiscoveredServerIds.Contains(currentId)),
                })
                .ToList();
        }

        private void RefreshCurrentView() => currentView = new(
            0, ServersData.Count,
            ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default)
        {
            if (command is not ConnectCommand connect)
                throw new NotSupportedException(command.GetType().Name);
            SubmittedCommands.Add((connect, actor));
            var result = ConnectResponder?.Invoke(connect)
                ?? CommandResult<ConnectResult>.Success(new ConnectResult(connect.Hostname));
            return Task.FromResult((CommandResult<TResult>)(object)result);
        }

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            queryCounts[query.GetType()] = QueryCountOf(query.GetType()) + 1;
            return query switch
            {
                GetProgramCatalogQuery => Task.FromResult((TResult)(object)ImmutableArray.Create(
                    new ProgramListingView("network-map", "Network Map Software", "Shows the network map.", 100m, ProgramOwned))),
                GetNetworkOverviewQuery => Task.FromResult((TResult)(object)new NetworkOverviewView(
                    ServersData.Count, ImmutableArray.CreateRange(ServersData))),
                GetPlayerProfileQuery => Task.FromResult((TResult)(object)new PlayerProfileView(
                    HomeId, currentId, "", ImmutableArray.CreateRange(ServersData.Select(server => server.Id)))),
                _ => throw new NotSupportedException(query.GetType().Name)
            };
        }

        private Guid IdOf(string hostname)
        {
            if (!ids.TryGetValue(hostname, out var id))
            {
                id = Guid.NewGuid();
                ids[hostname] = id;
            }

            return id;
        }

        private NetworkServerSummaryView Server(
            string hostname,
            IEnumerable<string> links,
            bool isCurrent = false,
            bool hasRootAccess = false,
            bool hasBackdoor = false,
            int openedPortCount = 0,
            int requiredPortCount = 0) => new(
                IdOf(hostname),
                hostname,
                ImmutableArray.CreateRange(links.Select(IdOf)),
                isCurrent, hasRootAccess, hasBackdoor, openedPortCount, requiredPortCount);

        private IEnumerable<NetworkServerSummaryView> StandardServers(bool archiveBackdoor, bool asymmetric) =>
        [
            Server("home", ["n00dles"], hasRootAccess: true, openedPortCount: 5, requiredPortCount: 5),
            Server("n00dles", ["home", "foodnstuff", "joesguns"], isCurrent: true, hasRootAccess: true, hasBackdoor: true, openedPortCount: 2, requiredPortCount: 2),
            Server("foodnstuff", ["n00dles", "meridian-bank", "sigma-cosmetics", "datavault"], openedPortCount: 1, requiredPortCount: 3),
            Server("joesguns", ["n00dles", "meridian-bank"], hasRootAccess: true, openedPortCount: 5, requiredPortCount: 5),
            asymmetric
                ? Server("meridian-bank", ["joesguns"], hasRootAccess: true, openedPortCount: 4, requiredPortCount: 5)
                : Server("meridian-bank", ["foodnstuff", "joesguns"], hasRootAccess: true, openedPortCount: 4, requiredPortCount: 5),
            Server("sigma-cosmetics", ["foodnstuff"], hasBackdoor: true, openedPortCount: 3, requiredPortCount: 5),
            Server("datavault", ["foodnstuff"]),
            Server("archive-zero", [], hasBackdoor: archiveBackdoor, openedPortCount: 0, requiredPortCount: 2),
        ];

        private int QueryCountOf(Type type) => queryCounts.GetValueOrDefault(type);

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            events.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
