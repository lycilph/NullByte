using NullByte.Core.Files;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Files;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameQueryProjectionTests
{
    [Fact]
    public async Task Game_PublishesLocationAndWorkingDirectoryChanges()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var homeId = new ServerId(Guid.NewGuid());
        var targetId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));
        network.AddServer(new Server(targetId, "foodnstuff", 100, 1_000, 2, 2, 4));
        network.Connect(homeId, targetId);

        var player = new Player(25, homeId);
        player.DiscoverServer(targetId);
        var fileSystem = new VirtualFileSystem();
        fileSystem.WriteFile(targetId, "scripts/main.cs", "Print(1);");

        var handlers = new CommandHandlerRegistry();
        handlers.Register(new ConnectCommandHandler());
        handlers.Register(new FileOperationCommandHandler());

        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow, fileSystem, new Botnet()),
            handlers,
            AllowAllActorPolicy.Instance,
            activityCatalog: ActivityCatalog.Empty);

        var locationChanged = new TaskCompletionSource<PlayerLocationChangedEvent>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var directoryChanged = new TaskCompletionSource<WorkingDirectoryChangedEvent>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Events.Subscribe(new CallbackObserver<GameEvent>(gameEvent =>
        {
            if (gameEvent is PlayerLocationChangedEvent location)
                locationChanged.TrySetResult(location);
            if (gameEvent is WorkingDirectoryChangedEvent directory)
                directoryChanged.TrySetResult(directory);
        }));

        var actor = new Actor(ActorKind.Terminal, string.Empty);
        var connect = await game.SubmitAsync(new ConnectCommand("foodnstuff"), actor, cancellationToken);
        Assert.True(connect.IsSuccess);

        var location = await locationChanged.Task.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken);
        Assert.Equal("foodnstuff", location.Hostname);
        Assert.False(location.HasRootAccess);

        var changeDirectory = await game.SubmitAsync(
            new FileOperationCommand(FileOperationKind.ChangeDirectory, ImmutableArray.Create("scripts")),
            actor,
            cancellationToken);
        Assert.True(changeDirectory.IsSuccess);

        var directory = await directoryChanged.Task.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken);
        Assert.Equal("scripts", directory.CurrentDirectory);
    }

    [Fact]
    public async Task Game_PublishesFileChangedEventsForVirtualFileWritesAndDeletes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var homeId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));

        var player = new Player(0, homeId);
        var fileSystem = new VirtualFileSystem();
        fileSystem.WriteFile(homeId, "notes.txt", "before");

        var handlers = new CommandHandlerRegistry();
        handlers.Register(new FileOperationCommandHandler());
        handlers.Register(new EditorFileCommandHandler());

        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow, fileSystem, new Botnet()),
            handlers,
            AllowAllActorPolicy.Instance,
            activityCatalog: ActivityCatalog.Empty);

        var changed = new TaskCompletionSource<FileChangedEvent>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Events.Subscribe(new CallbackObserver<GameEvent>(gameEvent =>
        {
            if (gameEvent is FileChangedEvent fileChanged
                && fileChanged.Path == "notes.txt"
                && fileChanged.Kind == "deleted")
            {
                changed.TrySetResult(fileChanged);
            }
        }));

        var actor = new Actor(ActorKind.Terminal, string.Empty);
        var remove = await game.SubmitAsync(
            new FileOperationCommand(FileOperationKind.Remove, ImmutableArray.Create("notes.txt")),
            actor,
            cancellationToken);
        Assert.True(remove.IsSuccess);

        var deleted = await changed.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        Assert.Equal(homeId.Value, deleted.ServerId);
        Assert.Equal("home", deleted.Hostname);
        Assert.Equal("notes.txt", deleted.Path);
        Assert.False(deleted.IsDirectory);

        var write = await game.SubmitAsync(
            new EditorFileCommand(EditorFileOperation.Write, "scripts/tool.cs", "code"),
            new Actor(ActorKind.Ui, string.Empty),
            cancellationToken);
        Assert.True(write.IsSuccess);
    }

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
    [Fact]
    public async Task NetworkOverview_CanConnect_FollowsConnectCommandAcceptanceRules()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var homeId = new ServerId(Guid.NewGuid());
        var adjacentId = new ServerId(Guid.NewGuid());
        var farId = new ServerId(Guid.NewGuid());
        var farBackdoorId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));
        network.AddServer(new Server(adjacentId, "adjacent", 100, 1_000, 2, 2, 4));
        network.AddServer(new Server(farId, "far", 100, 1_000, 2, 2, 4));
        network.AddServer(new Server(farBackdoorId, "far-backdoor", 100, 1_000, 2, 2, 4, hasBackdoor: true));
        network.Connect(homeId, adjacentId);
        network.Connect(adjacentId, farId);
        network.Connect(farId, farBackdoorId);

        var player = new Player(25, homeId);
        player.DiscoverServer(adjacentId);
        player.DiscoverServer(farId);
        player.DiscoverServer(farBackdoorId);

        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetNetworkOverviewQueryHandler());
        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow, new VirtualFileSystem(), new Botnet()),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queryHandlers, activityCatalog: ActivityCatalog.Empty);

        var overview = await game.QueryAsync(new GetNetworkOverviewQuery(), cancellationToken);

        var byHostname = overview.DiscoveredServers.ToDictionary(server => server.Hostname);
        Assert.False(byHostname["home"].CanConnect);          // current server
        Assert.True(byHostname["adjacent"].CanConnect);       // directly linked
        Assert.False(byHostname["far"].CanConnect);           // not adjacent, no backdoor
        Assert.True(byHostname["far-backdoor"].CanConnect);   // backdoor works from anywhere
    }

    private sealed class CallbackObserver<T>(Action<T> onNext) : IObserver<T>
    {
        public void OnNext(T value) => onNext(value);
        public void OnError(Exception error) => throw error;
        public void OnCompleted() { }
    }
}
