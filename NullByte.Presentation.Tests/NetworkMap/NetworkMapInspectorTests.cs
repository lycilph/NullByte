using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.NetworkMap;

public sealed class NetworkMapInspectorTests
{
    private static NetworkMapNodeViewModel Node(NetworkMapPageViewModel viewModel, string hostname) =>
        viewModel.AllServers.Single(node => node.Hostname == hostname);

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
    public async Task InspectorDetails_LoadOnCurrentThenSelectionAndFormatFields()
    {
        using var host = new NetworkMapTestHost();
        var foodId = host.Servers.Single(server => server.Hostname == "foodnstuff").ServerId;
        host.Details["foodnstuff"] = new ServerDetailsQueryResult(
            foodId,
            "foodnstuff",
            12_345m,
            50_000m,
            5.5d,
            2.25d,
            7.5d,
            9,
            1.25d,
            16d,
            false,
            ["meridian-bank", "n00dles"],
            [ServerPort.Ssh, ServerPort.Http],
            [ServerPort.Ssh],
            2,
            true,
            true);
        using var page = host.CreatePage();

        await page.ActivateAsync();

        Assert.True(page.HasDetails);
        Assert.Equal("8 GB", page.DetailsRamText);
        Assert.Equal("n00dles", page.InspectorServer?.Hostname);

        Select(page, "foodnstuff");
        await WaitUntilAsync(() => page.DetailsRamText == "16 GB");

        Assert.True(page.HasDetails);
        Assert.True(page.HasDetailsStatus == false);
        Assert.Equal("$12,345.00 / $50,000.00", page.DetailsMoneyText);
        Assert.Equal("5.5 / 2.25", page.DetailsSecurityText);
        Assert.Equal("9", page.DetailsRequiredHackingLevelText);
        Assert.Equal("7.5", page.DetailsDifficultyText);
        Assert.Equal("1.25", page.DetailsGrowthText);
        Assert.Equal("16 GB", page.DetailsRamText);
        Assert.Equal("SSH, HTTP", page.DetailsSupportedPortsText);
        Assert.Equal("SSH", page.DetailsOpenPortsText);
        Assert.Equal("2", page.DetailsRequiredPortsText);
        Assert.Equal("Root access", page.DetailsRootText);
        Assert.Equal("Backdoor installed", page.DetailsBackdoorText);
        Assert.Equal("meridian-bank, n00dles", page.DetailsNeighboursText);
    }

    [Fact]
    public async Task InspectorDetails_NullResultShowsUnavailableWhileLegacyInspectorRemains()
    {
        using var host = new NetworkMapTestHost();
        host.Details["foodnstuff"] = null;
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Select(page, "foodnstuff");
        await WaitUntilAsync(() => page.DetailsStatusText == "Server details are unavailable.");

        Assert.False(page.HasDetails);
        Assert.True(page.HasDetailsStatus);
        Assert.Equal("foodnstuff", page.InspectorServer?.Hostname);
        Assert.True(page.CanConnect);
        Assert.Equal("Adjacent to n00dles.", page.ConnectReason);
    }

    [Fact]
    public async Task InspectorDetails_StaleSelectionResultIsDropped()
    {
        using var host = new NetworkMapTestHost();
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var foodId = host.Servers.Single(server => server.Hostname == "foodnstuff").ServerId;
        host.Game.AsyncQueryHandler = (query, _) =>
        {
            if (query is GetServerDetailsQuery { Hostname: "foodnstuff" })
                return pending.Task;
            return Task.FromResult(host.Game.QueryHandler!(query));
        };
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Select(page, "foodnstuff");
        Assert.False(page.HasDetails);
        Assert.True(page.IsDetailsLoading);

        Select(page, "home");
        await WaitUntilAsync(() => page.HasDetails && page.DetailsRamText == "8 GB");

        pending.SetResult(new ServerDetailsQueryResult(
            foodId,
            "foodnstuff",
            1m,
            2m,
            3d,
            4d,
            5d,
            6,
            7d,
            99d,
            false,
            [],
            [],
            [],
            0,
            false,
            false));
        await Task.Yield();

        Assert.True(page.HasDetails);
        Assert.Equal("8 GB", page.DetailsRamText);
        Assert.Equal("home", page.InspectorServer?.Hostname);
    }

    [Fact]
    public async Task ClearSelection_LoadsCurrentServerDetailsAgain()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "foodnstuff");
        await WaitUntilAsync(() => page.InspectorServer?.Hostname == "foodnstuff");

        page.ClearSelectionCommand.Execute(null);

        await WaitUntilAsync(() => page.InspectorServer?.Hostname == "n00dles" && page.HasDetails);
        Assert.Equal("n00dles", page.InspectorServer?.Hostname);
    }

    [Fact]
    public async Task ConnectEnablementAndReasons_FollowOverviewCapabilityAndGraph()
    {
        using var host = new NetworkMapTestHost();
        using var page = host.CreatePage();
        await page.ActivateAsync();

        Assert.False(page.CanConnect);
        Assert.Equal("You are already here.", page.ConnectReason);

        page.ClearSelectionCommand.Execute(null);
        Assert.False(page.CanConnect);
        Assert.Equal("Select a server to connect.", page.ConnectReason);

        Select(page, "sigma-cosmetics");
        Assert.False(page.CanConnect);
        Assert.Equal("Not adjacent to n00dles and no backdoor — travel via home first.", page.ConnectReason);

        Select(page, "datavault");
        Assert.False(page.CanConnect);
        Assert.Equal("No discovered path from n00dles.", page.ConnectReason);

        Select(page, "foodnstuff");
        Assert.True(page.CanConnect);
        Assert.Equal("Adjacent to n00dles.", page.ConnectReason);

        Select(page, "meridian-bank");
        Assert.True(page.CanConnect);
        Assert.Equal("Has a backdoor — Connect works from anywhere.", page.ConnectReason);

        Select(page, "foodnstuff");
        host.Unlocked.Remove(UnlockIds.NetworkConnect);
        host.PublishView();
        await WaitUntilAsync(() => !page.CanConnect);

        Assert.Equal("Requires network.connect.", page.ConnectReason);
    }

    [Fact]
    public async Task Connect_SubmitsAsUiReportsSuccessAndKeepsSelection()
    {
        using var host = new NetworkMapTestHost();
        var sent = new List<(object Command, Actor Actor)>();
        host.Game.SendHandler = (command, actor) =>
        {
            sent.Add((command, actor));
            return Task.FromResult<object?>(CommandResult<string>.Success("foodnstuff"));
        };
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "foodnstuff");

        await page.ConnectToSelectedCommand.ExecuteAsync(null);

        var (command, actor) = Assert.Single(sent);
        var connect = Assert.IsType<ConnectCommand>(command);
        Assert.Equal("foodnstuff", connect.Hostname);
        Assert.Equal(Actor.Ui, actor);
        Assert.Equal("Connected to foodnstuff.", page.StatusText);
        Assert.Equal("foodnstuff", page.SelectedServer?.Hostname);
        Assert.Equal("foodnstuff", page.InspectorServer?.Hostname);
    }

    [Fact]
    public async Task Connect_RejectionShowsCoreMessageWithoutChangingSelection()
    {
        using var host = new NetworkMapTestHost();
        host.Game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<string>.Rejected(
                "server-not-adjacent",
                "Server 'foodnstuff' is not directly connected to the current server and has no backdoor."));
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "foodnstuff");
        var overviewQueries = host.OverviewQueryCount;

        await page.ConnectToSelectedCommand.ExecuteAsync(null);

        Assert.Equal(
            "Server 'foodnstuff' is not directly connected to the current server and has no backdoor.",
            page.StatusText);
        Assert.Equal("foodnstuff", page.SelectedServer?.Hostname);
        Assert.True(page.CanConnect);
        Assert.Equal(overviewQueries, host.OverviewQueryCount);
    }

    [Fact]
    public async Task Connect_ExceptionShowsMessage()
    {
        using var host = new NetworkMapTestHost();
        host.Game.SendHandler = (_, _) => throw new InvalidOperationException("Connect exploded.");
        using var page = host.CreatePage();
        await page.ActivateAsync();
        Select(page, "foodnstuff");

        await page.ConnectToSelectedCommand.ExecuteAsync(null);

        Assert.Equal("Connect exploded.", page.StatusText);
        Assert.Equal("foodnstuff", page.SelectedServer?.Hostname);
    }

    [Fact]
    public async Task Connect_WhenDisabled_DoesNotSubmitCommand()
    {
        using var host = new NetworkMapTestHost();
        var sent = 0;
        host.Game.SendHandler = (_, _) =>
        {
            sent++;
            return Task.FromResult<object?>(CommandResult<string>.Success("x"));
        };
        using var page = host.CreatePage();
        await page.ActivateAsync();

        await page.ConnectToSelectedCommand.ExecuteAsync(null);

        Assert.Equal(0, sent);
    }
}
