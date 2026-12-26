using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Persistence;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class BotnetTests
{
    [Fact]
    public void PurchaseNode_WithoutFunds_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new PurchaseBotnetNodeCommand(), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("insufficient-funds", result.RejectionCode);
        Assert.Empty(engine.ExecuteQuery(new GetBotnetQuery()).Nodes);
    }

    [Fact]
    public void PurchaseNode_WithFunds_ChargesAndProducesIncomeEachStep()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new EarnMoneyCommand(1_000m), Actor.Terminal);

        var result = engine.ExecuteCommand(new PurchaseBotnetNodeCommand(), Actor.Terminal);
        TestGame.RunSteps(engine, 20);

        Assert.True(result.IsSuccess);
        var botnet = engine.ExecuteQuery(new GetBotnetQuery());
        Assert.Equal(1.5m, botnet.TotalEarned, 4);
        Assert.Equal(1_850m, botnet.NextNodeCost);
        Assert.Equal(1.5m, engine.ExecuteQuery(new GetMoneyQuery()), 4);
    }

    [Fact]
    public void UpgradeNode_UnknownIndex_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new UpgradeBotnetNodeCommand(0, BotnetUpgradeKind.Level), Actor.Terminal);

        Assert.Equal("botnet-node-not-found", result.RejectionCode);
    }

    [Fact]
    public void RestoreSnapshot_WithBotnet_KeepsNodes()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new EarnMoneyCommand(1_500m), Actor.Terminal);
        engine.ExecuteCommand(new PurchaseBotnetNodeCommand(), Actor.Terminal);
        engine.ExecuteCommand(new UpgradeBotnetNodeCommand(0, BotnetUpgradeKind.Level), Actor.Terminal);

        var restored = TestGame.CreateRestoredEngine(engine.ExecuteQuery(new GetSaveSnapshotQuery()));

        var node = Assert.Single(restored.ExecuteQuery(new GetBotnetQuery()).Nodes);
        Assert.Equal(2, node.Level);
    }
}
