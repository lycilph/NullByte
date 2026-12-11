using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class FactionCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public async Task EvaluateFactionInvitationsCommand_WhenRequirementsAreMet_InvitesPlayer()
    {
        var faction = CreateFaction("ghostline");
        var catalog = new FactionCatalog([faction]);
        var skills = new SkillFormulas(new BalanceConfig());
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new EvaluateFactionInvitationsCommandHandler(catalog, skills));
        handlers.Register(new JoinFactionCommandHandler(catalog));
        var state = CreateState();
        await using var game = CreateGame(state, handlers, catalog, skills);

        var result = await game.SubmitAsync(
            new EvaluateFactionInvitationsCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(["ghostline"], result.Value);
        var view = await game.QueryAsync(new GetFactionStateQuery(), TestContext.Current.CancellationToken);
        Assert.True(view.Factions.Single().IsInvited);
    }

    [Fact]
    public async Task JoinFactionCommand_WhenFactionIsEnemyOfCurrentMembership_IsRejected()
    {
        var first = CreateFaction("nightwatch", enemies: ["redline"]);
        var second = CreateFaction("redline", enemies: ["nightwatch"]);
        var catalog = new FactionCatalog([first, second]);
        var skills = new SkillFormulas(new BalanceConfig());
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new EvaluateFactionInvitationsCommandHandler(catalog, skills));
        handlers.Register(new JoinFactionCommandHandler(catalog));
        var state = CreateState();
        state.Factions.Invite("nightwatch");
        state.Factions.Invite("redline");
        await using var game = CreateGame(state, handlers, catalog, skills);

        var firstJoin = await game.SubmitAsync(new JoinFactionCommand("nightwatch"), Terminal, TestContext.Current.CancellationToken);
        var secondJoin = await game.SubmitAsync(new JoinFactionCommand("redline"), Terminal, TestContext.Current.CancellationToken);

        Assert.True(firstJoin.IsSuccess);
        Assert.Equal(CommandResultStatus.Rejected, secondJoin.Status);
        Assert.Equal("faction-enemy-membership", secondJoin.Code);
        var view = await game.QueryAsync(new GetFactionStateQuery(), TestContext.Current.CancellationToken);
        Assert.True(view.Factions.Single(faction => faction.Id == "nightwatch").IsJoined);
        Assert.False(view.Factions.Single(faction => faction.Id == "redline").IsJoined);
    }


    [Fact]
    public async Task StartFactionWorkCommand_WhenMemberAndWorkIsAvailable_StartsActivityWithFavorSnapshot()
    {
        var faction = CreateFaction("ghostline");
        var catalog = new FactionCatalog([faction]);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new StartFactionWorkCommandHandler(catalog));
        var state = CreateState();
        state.Factions.Invite("ghostline");
        state.Factions.Join("ghostline");
        state.Factions.AddFavor("ghostline", 12);
        await using var game = CreateGame(state, handlers, catalog, new SkillFormulas(new BalanceConfig()));

        var result = await game.SubmitAsync(
            new StartFactionWorkCommand("ghostline", FactionWorkKind.Hacking),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(ActivityKind.FactionWork, state.Activities.Current!.Kind);
        Assert.Equal(FactionWorkKind.Hacking, state.Activities.Current.FactionWorkKind);
        Assert.Equal(12, state.Activities.Current.FactionFavorAtStart);
    }

    [Fact]
    public async Task StartFactionWorkCommand_WhenNotFactionMember_IsRejected()
    {
        var catalog = new FactionCatalog([CreateFaction("ghostline")]);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new StartFactionWorkCommandHandler(catalog));
        await using var game = CreateGame(CreateState(), handlers, catalog, new SkillFormulas(new BalanceConfig()));

        var result = await game.SubmitAsync(
            new StartFactionWorkCommand("ghostline", FactionWorkKind.Hacking),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("faction-membership-required", result.Code);
    }

    private static GameState CreateState()
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        network.AddServer(home);
        return new GameState(new Player(1000, home.Id), network, DateTimeOffset.UtcNow);
    }

    private static FactionDefinition CreateFaction(string id, IReadOnlyList<string>? enemies = null) =>
        new(id, id, "Test faction", new FactionRequirements(), enemies ?? [], [FactionWorkKind.Hacking, FactionWorkKind.Field, FactionWorkKind.Security]);

    private static Game CreateGame(GameState state, CommandHandlerRegistry handlers, FactionCatalog catalog, SkillFormulas skills)
    {
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetFactionStateQueryHandler(catalog));
        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            skillFormulas: skills,
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty);
    }
}
