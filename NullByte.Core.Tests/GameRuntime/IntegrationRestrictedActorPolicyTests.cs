using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class IntegrationRestrictedActorPolicyTests
{
    private static readonly Actor Integration = new(ActorKind.Integration, "vscode-session-1");
    private static readonly Actor Ui = new(ActorKind.Ui, string.Empty);

    [Theory]
    [InlineData(EditorFileOperation.Read)]
    [InlineData(EditorFileOperation.Write)]
    public void Evaluate_IntegrationActorWithEditorFileCommand_AllowsOperation(EditorFileOperation operation)
    {
        var policy = new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance);

        var decision = policy.Evaluate(
            Integration,
            new EditorFileCommand(operation, "scripts/main.cs"),
            CreateState());

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Evaluate_IntegrationActorWithEditorDirectoryCommand_AllowsOperation()
    {
        var policy = new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance);

        var decision = policy.Evaluate(
            Integration,
            new EditorDirectoryCommand(Guid.NewGuid(), string.Empty),
            CreateState());

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Evaluate_IntegrationActorWithUnapprovedCommand_RejectsCommand()
    {
        var policy = new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance);

        var decision = policy.Evaluate(
            Integration,
            new AddPlayerMoneyCommand(100),
            CreateState());

        Assert.False(decision.IsAllowed);
        Assert.Equal("integration-command-forbidden", decision.Code);
    }

    [Fact]
    public void Evaluate_NonIntegrationActor_UsesWrappedPolicy()
    {
        var policy = new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance);

        var decision = policy.Evaluate(
            Ui,
            new AddPlayerMoneyCommand(100),
            CreateState());

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Evaluate_IntegrationActorWithUnknownEditorOperation_RejectsOperation()
    {
        var policy = new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance);

        var decision = policy.Evaluate(
            Integration,
            new EditorFileCommand((EditorFileOperation)999, "scripts/main.cs"),
            CreateState());

        Assert.False(decision.IsAllowed);
        Assert.Equal("integration-command-forbidden", decision.Code);
    }

    private static GameState CreateState()
    {
        var network = new Network();
        network.AddServer(new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true));
        return new GameState(new Player(0), network, DateTimeOffset.UnixEpoch);
    }
}
