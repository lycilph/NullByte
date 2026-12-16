using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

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

    public static TheoryData<ICommand> ForbiddenCommandsForScripts() =>
    [
        new AddPlayerMoneyCommand(1),
        new PurchaseProgramCommand("nuke"),
        new PurchaseAugmentationCommand("synaptic-bridge"),
        new JoinFactionCommand("ghostline"),
        new StartFactionWorkCommand("ghostline", "Hacking"),
        new EvaluateFactionInvitationsCommand(),
        new FileOperationCommand(FileOperationKind.List, ImmutableArray<string>.Empty),
        new EditorFileCommand(EditorFileOperation.Read, "notes.txt"),
    ];

    [Theory]
    [MemberData(nameof(ForbiddenCommandsForScripts))]
    public void Evaluate_ScriptActorWithAnyForbiddenCommand_IsRejected(ICommand command)
    {
        var policy = ScriptRestrictedActorPolicy.Instance;

        var decision = policy.Evaluate(Script, command, CreateState());

        Assert.False(decision.IsAllowed);
        Assert.Equal("script-command-forbidden", decision.Code);
    }

    [Fact]
    public async Task GameFactory_ProductionGame_EnforcesScriptPolicyAndRegistersM9Handlers()
    {
        var factory = new GameFactory(
            new StubInitialNetworkProvider(),
            new BalanceConfig(),
            TestActivityCatalogProvider.Instance,
            new FixedRandomSource(0.5),
            programCatalogProvider: TestProgramCatalogProvider.Instance);
        await using var game = factory.CreateNewGame(ProgressionMode.Freeplay);
        var queries = Assert.IsType<IGameQueries>(game, exactMatch: false);

        var rejected = await game.SubmitAsync(
            new AddPlayerMoneyCommand(500), Script, TestContext.Current.CancellationToken);
        Assert.Equal("script-command-forbidden", rejected.Code);

        var allowed = await game.SubmitAsync(
            new AddPlayerMoneyCommand(500), Ui, TestContext.Current.CancellationToken);
        Assert.True(allowed.IsSuccess);

        var details = await queries.QueryAsync(
            new GetServerDetailsByHostnameQuery("home"), TestContext.Current.CancellationToken);
        Assert.NotNull(details);

        var listed = await game.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.List, details!.Id, ""),
            Script, TestContext.Current.CancellationToken);
        Assert.True(listed.IsSuccess, listed.Message);

        var sleep = game.SubmitAsync(
            new SleepCommand(TimeSpan.FromHours(1)), Script, TestContext.Current.CancellationToken);
        var cancelled = await game.SubmitAsync(
            new CancelOwnedOperationsCommand(), Script, TestContext.Current.CancellationToken);
        Assert.True(cancelled.IsSuccess);
        var sleepResult = await sleep.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("operation-canceled", sleepResult.Code);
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

    private sealed class StubInitialNetworkProvider : IInitialNetworkProvider
    {
        public InitialNetworkDefinition Load() => new(
            [new InitialServerDefinition("home", 0, 0, 1, 1, 8, true) { IsHomeServer = true }],
            []);
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }
}
