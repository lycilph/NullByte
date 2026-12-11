using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class ScriptRestrictedActorPolicyTests
{
    private static readonly Actor Script = new(ActorKind.Script, "process-1");
    private static readonly Actor Ui = new(ActorKind.Ui, string.Empty);
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public void Evaluate_ScriptActorWithForbiddenCommand_IsRejected()
    {
        var policy = ScriptRestrictedActorPolicy.Instance;
        var state = CreateState();

        var decision = policy.Evaluate(Script, new AddPlayerMoneyCommand(100), state);

        Assert.False(decision.IsAllowed);
        Assert.Equal("script-command-forbidden", decision.Code);
    }

    [Fact]
    public void Evaluate_ScriptActorWithGameplayCommand_IsAllowed()
    {
        var policy = ScriptRestrictedActorPolicy.Instance;
        var state = CreateState();

        var decision = policy.Evaluate(Script, new HackCommand(), state);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Evaluate_UiActorWithDebugMoneyCommand_IsAllowed()
    {
        var policy = ScriptRestrictedActorPolicy.Instance;
        var state = CreateState();

        var decision = policy.Evaluate(Ui, new AddPlayerMoneyCommand(100), state);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Evaluate_TerminalActorWithProgramPurchase_IsAllowed()
    {
        var policy = ScriptRestrictedActorPolicy.Instance;
        var state = CreateState();

        var decision = policy.Evaluate(Terminal, new PurchaseProgramCommand("nuke"), state);

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public async Task SubmitAsync_ScriptActorAddPlayerMoney_IsRejectedWithoutMutatingMoney()
    {
        var state = CreateState();
        var handlers = new CommandHandlerRegistry();
        handlers.Register<AddPlayerMoneyCommand, AddPlayerMoneyResult>(new AddPlayerMoneyCommandHandler());
        await using var game = new Game(
            state, handlers, ScriptRestrictedActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var rejected = await game.SubmitAsync(
            new AddPlayerMoneyCommand(500), Script, TestContext.Current.CancellationToken);
        var allowed = await game.SubmitAsync(
            new AddPlayerMoneyCommand(500), Ui, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, rejected.Status);
        Assert.Equal("script-command-forbidden", rejected.Code);
        Assert.True(allowed.IsSuccess);
        Assert.Equal(500m, game.Current.PlayerMoney);
    }

    private static GameState CreateState()
    {
        var network = new Network();
        network.AddServer(new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true));
        return new GameState(new Player(0), network, DateTimeOffset.UnixEpoch);
    }
}
