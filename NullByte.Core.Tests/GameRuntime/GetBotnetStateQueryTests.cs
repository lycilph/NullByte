using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GetBotnetStateQueryTests
{
    [Fact]
    public void Handle_ProjectsCurrentBotnetState_WithoutLifetimeEarnings()
    {
        var state = GameRuntimeTestFactory.CreateState();
        var node = state.Botnet.AddNode();
        state.Botnet.RecordEarnings(125.5);
        var formulas = new BotnetFormulas(new BalanceConfig());
        var handler = new GetBotnetStateQueryHandler(formulas);

        var result = handler.Handle(new GetBotnetStateQuery(), state);

        var projectedNode = Assert.Single(result.Nodes);
        Assert.Equal(1, result.NodeCount);
        Assert.Equal(formulas.CalculateTotalProduction(state.Botnet), result.ProductionPerSecond);
        Assert.Equal(
            (decimal)formulas.CalculateNodePurchaseCost(state.Botnet.NodeCount),
            result.NextNodeCost);
        Assert.Equal(0, projectedNode.Index);
        Assert.Equal(node.Level, projectedNode.Level);
        Assert.Equal(node.Ram, projectedNode.Ram);
        Assert.Equal(node.Cores, projectedNode.Cores);
        Assert.Equal(formulas.CalculateNodeProduction(node), projectedNode.ProductionPerSecond);
        Assert.Equal(
            (decimal)formulas.CalculateUpgradeCost(node, NullByte.Domain.Botnets.BotnetUpgradeKind.Level)!.Value,
            projectedNode.LevelUpgradeCost);
        Assert.DoesNotContain("TotalEarned", typeof(BotnetStateView).GetProperties().Select(property => property.Name));
    }
}
