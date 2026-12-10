using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Files;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameQueryProjectionTests
{
    [Fact]
    public async Task Queries_ReturnPurposeSpecificData_AndDoNotExposeUndiscoveredServers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var homeId = new ServerId(Guid.NewGuid());
        var discoveredId = new ServerId(Guid.NewGuid());
        var hiddenId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));
        network.AddServer(new Server(discoveredId, "foodnstuff", 100, 1_000, 2, 2, 4));
        network.AddServer(new Server(hiddenId, "hidden-host", 200, 2_000, 3, 3, 4));
        network.Connect(homeId, discoveredId);
        network.Connect(discoveredId, hiddenId);

        var player = new Player(25, homeId);
        player.DiscoverServer(discoveredId);
        player.Skills.AddExperience(SkillKind.Hacking, 42);

        var fileSystem = new VirtualFileSystem();
        fileSystem.WriteFile(homeId, "scripts/tool.cs", "Print(1);");
        fileSystem.WriteFile(hiddenId, "secret.txt", "not discoverable");

        var botnet = new Botnet();
        botnet.AddNode();
        botnet.RecordEarnings(12);

        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetPlayerProfileQueryHandler());
        queryHandlers.Register(new GetNetworkOverviewQueryHandler());
        queryHandlers.Register(new GetServerDetailsQueryHandler());
        queryHandlers.Register(new GetDirectoryListingQueryHandler());
        queryHandlers.Register(new GetFileContentQueryHandler());
        queryHandlers.Register(new GetBotnetConfigurationQueryHandler(new BalanceConfig()));

        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow, fileSystem, botnet),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queryHandlers, activityCatalog: ActivityCatalog.Empty);

        Assert.Equal(new TerminalLocationView("home", string.Empty, true), game.Current.TerminalLocation);

        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken);
        Assert.Equal(homeId.Value, profile.HomeServerId);
        Assert.Equal(homeId.Value, profile.CurrentServerId);
        Assert.Equal(2, profile.DiscoveredServerIds.Length);

        var overview = await game.QueryAsync(new GetNetworkOverviewQuery(), cancellationToken);
        Assert.Equal(2, overview.DiscoveredServerCount);
        Assert.DoesNotContain(overview.DiscoveredServers, server => server.Id == hiddenId.Value);
        var discovered = await game.QueryAsync(new GetServerDetailsQuery(discoveredId.Value), cancellationToken);
        Assert.NotNull(discovered);
        Assert.Equal("foodnstuff", discovered.Hostname);
        Assert.DoesNotContain(discovered.ConnectedDiscoveredServerIds, id => id == hiddenId.Value);
        Assert.Null(await game.QueryAsync(new GetServerDetailsQuery(hiddenId.Value), cancellationToken));

        var directory = await game.QueryAsync(new GetDirectoryListingQuery(homeId.Value, ""), cancellationToken);
        Assert.NotNull(directory);
        Assert.Contains(directory.Entries, entry => entry.Name == "scripts" && entry.IsDirectory);
        Assert.Null(await game.QueryAsync(new GetDirectoryListingQuery(hiddenId.Value, ""), cancellationToken));

        var file = await game.QueryAsync(new GetFileContentQuery(homeId.Value, "scripts/tool.cs"), cancellationToken);
        Assert.NotNull(file);
        Assert.Equal("Print(1);", file.Content);
        Assert.Null(await game.QueryAsync(new GetFileContentQuery(hiddenId.Value, "secret.txt"), cancellationToken));

        var botnetConfiguration = await game.QueryAsync(new GetBotnetConfigurationQuery(), cancellationToken);
        Assert.Equal(200, botnetConfiguration.MaximumLevel);
        Assert.Equal("Upgrade RAM", botnetConfiguration.RamUpgradeLabel);
    }
}
