using NullByte.Core.Conditions;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class ProgramCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);
    private static readonly ProgramCatalog Catalog = new(
    [
        new("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"]),
        new("brutessh", "BruteSSH", "Open SSH.", 1_000m, ["port.ssh"]),
        new("ftpcrack", "FTPCrack", "Open FTP.", 10_000m, ["port.ftp"]),
        new("relaysmtp", "relaySMTP", "Open SMTP.", 50_000m, ["port.smtp"])
    ],
    new GameplayProgressionCatalog(
    [
        new("action.nuke", "NUKE", "Gain root access.", false, null),
        new("port.ssh", "SSH", "Open SSH ports.", false, null),
        new("port.ftp", "FTP", "Open FTP ports.", false, null),
        new("port.smtp", "SMTP", "Open SMTP ports.", false, null)
    ], [], []));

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
    public async Task PurchaseProgram_UnsatisfiedMilestoneCondition_IsRejected()
    {
        var catalog = new ProgramCatalog(
            [new ProgramOffer(
                "restricted-tool",
                "Restricted Tool",
                "A tool unlocked by progression.",
                100m,
                [],
                new MilestoneCompletedGameCondition("milestone.ready"))],
            new GameplayProgressionCatalog(
                [],
                [],
                [new ProgressionMilestone("milestone.ready", "Ready", "Complete the prerequisite.", "server.hack-completed", [], [])]));
        var state = CreateState(new Player(1_000m), out _);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseProgramCommand, ProgramPurchaseResult>(new PurchaseProgramCommandHandler(catalog));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new PurchaseProgramCommand("restricted-tool"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.Equal("program-locked", result.Code);
        Assert.False(state.Player.OwnsProgram("restricted-tool"));
    }

    [Fact]
    public async Task PurchaseProgram_CompletedMilestoneCondition_AllowsPurchase()
    {
        var catalog = new ProgramCatalog(
            [new ProgramOffer(
                "restricted-tool",
                "Restricted Tool",
                "A tool unlocked by progression.",
                100m,
                [],
                new MilestoneCompletedGameCondition("milestone.ready"))],
            new GameplayProgressionCatalog(
                [],
                [],
                [new ProgressionMilestone("milestone.ready", "Ready", "Complete the prerequisite.", "server.hack-completed", [], [])]));
        var state = CreateState(new Player(1_000m), out _);
        state.Progression.CompleteMilestone("milestone.ready");
        var handlers = new CommandHandlerRegistry();
        handlers.Register<PurchaseProgramCommand, ProgramPurchaseResult>(new PurchaseProgramCommandHandler(catalog));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new PurchaseProgramCommand("restricted-tool"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(state.Player.OwnsProgram("restricted-tool"));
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

        var withoutProgram = await game.SubmitAsync(new OpenServerPortCommand("ssh"), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("capability-required", withoutProgram.Code);

        var purchase = await game.SubmitAsync(new PurchaseProgramCommand("brutessh"), Terminal, TestContext.Current.CancellationToken);
        Assert.True(purchase.IsSuccess);
        var smtpPurchase = await game.SubmitAsync(new PurchaseProgramCommand("relaysmtp"), Terminal, TestContext.Current.CancellationToken);
        Assert.True(smtpPurchase.IsSuccess);
        var unsupported = await game.SubmitAsync(new OpenServerPortCommand("smtp"), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("port-not-supported", unsupported.Code);
        var opened = await game.SubmitAsync(new OpenServerPortCommand("ssh"), Terminal, TestContext.Current.CancellationToken);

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
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills, Catalog));
        await using var game = new Game(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("nuke"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("brutessh"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new PurchaseProgramCommand("ftpcrack"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await game.SubmitAsync(new OpenServerPortCommand("ssh"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);

        var tooFewPorts = await game.SubmitAsync(new NukeCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.Equal("not-enough-open-ports", tooFewPorts.Code);

        Assert.True((await game.SubmitAsync(new OpenServerPortCommand("ftp"), Terminal, TestContext.Current.CancellationToken)).IsSuccess);
        var result = await game.SubmitAsync(new NukeCommand(), Terminal, TestContext.Current.CancellationToken);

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
        player.ConnectToServer(target.Id);
        return new GameState(player, network, DateTimeOffset.UtcNow);
    }
}
