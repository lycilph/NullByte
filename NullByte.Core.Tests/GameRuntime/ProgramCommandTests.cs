using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class ProgramCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);
    private static readonly ProgramCatalog Catalog = new([
        new("nuke", "NUKE", "Gain root access.", 100m, [], null),
        new("brutessh", "BruteSSH", "Open SSH.", 1_000m, [], ServerPort.Ssh),
        new("ftpcrack", "FTPCrack", "Open FTP.", 10_000m, [], ServerPort.Ftp),
        new("relaysmtp", "relaySMTP", "Open SMTP.", 50_000m, [], ServerPort.Smtp)
    ]);

    [Fact]
    public async Task PurchaseProgram_InsufficientFunds_IsRejectedWithoutOwnership()
    {
        var player = new Player(99);
        var state = CreateState(player, out _);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseProgramCommand, ProgramPurchaseResult>(new PurchaseProgramCommandHandler(Catalog));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(new PurchaseProgramCommand("nuke"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("insufficient-funds", result.Code);
        Assert.False(player.OwnsProgram("nuke"));
        Assert.Equal(99m, player.Money);
    }

    [Fact]
    public async Task OpenServerPort_RequiresOwnedProgramAndSupportedPort()
    {
        var player = new Player(100_000);
        var state = CreateState(player, out var server);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseProgramCommand, ProgramPurchaseResult>(new PurchaseProgramCommandHandler(Catalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(Catalog));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var withoutProgram = await game.SubmitAsync(new OpenServerPortCommand(server.Hostname, ServerPort.Ssh), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("program-required", withoutProgram.Code);

        var purchase = await game.SubmitAsync(new PurchaseProgramCommand("brutessh"), Terminal, TestContext.Current.CancellationToken);
        Assert.True(purchase.IsSuccess);
        var smtpPurchase = await game.SubmitAsync(new PurchaseProgramCommand("relaysmtp"), Terminal, TestContext.Current.CancellationToken);
        Assert.True(smtpPurchase.IsSuccess);
        var unsupported = await game.SubmitAsync(new OpenServerPortCommand(server.Hostname, ServerPort.Smtp), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("port-not-supported", unsupported.Code);
        var opened = await game.SubmitAsync(new OpenServerPortCommand(server.Hostname, ServerPort.Ssh), Terminal, TestContext.Current.CancellationToken);

        Assert.True(opened.IsSuccess);
        Assert.True(server.HasPortOpen(ServerPort.Ssh));
        Assert.Equal(1, opened.Value!.OpenedPorts);
    }

    [Fact]
    public async Task Nuke_WithProgramRequiredSkillAndEnoughOpenPorts_GrantsRootAccess()
    {
        var player = new Player(20_000);
        var state = CreateState(player, out var server, requiredPorts: 2);
        var balance = new BalanceConfig();
        var skills = new SkillFormulas(balance);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseProgramCommand, ProgramPurchaseResult>(new PurchaseProgramCommandHandler(Catalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(Catalog));
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("nuke"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("brutessh"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("ftpcrack"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new OpenServerPortCommand(server.Hostname, ServerPort.Ssh), Terminal, TestContext.Current.CancellationToken)).IsSuccess);

        var tooFewPorts = await game.SubmitAsync(new NukeCommand(server.Hostname), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("not-enough-open-ports", tooFewPorts.Code);

        Assert.True((await game.SubmitAsync(new OpenServerPortCommand(server.Hostname, ServerPort.Ftp), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        var result = await game.SubmitAsync(new NukeCommand(server.Hostname), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(server.HasRootAccess);
    }

    private static GameState CreateState(Player player, out Server target, int requiredPorts = 0)
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, hasRootAccess: true);
        target = new Server(new ServerId(Guid.NewGuid()), "target", 0, 0, 1, 1, 8,
            requiredHackingLevel: 1,
            ports: [ServerPort.Ssh, ServerPort.Ftp],
            requiredPorts: requiredPorts);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        network.Connect(home.Id, target.Id);
        player.DiscoverServer(target.Id);
        return new GameState(player, network, DateTimeOffset.UtcNow);
    }
}
