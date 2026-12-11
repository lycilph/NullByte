using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Requests the botnet's state, which changes only after botnet commands.</summary>
public sealed record GetBotnetStateQuery : IGameQuery<BotnetStateView>;

internal sealed class GetBotnetStateQueryHandler(BotnetFormulas formulas)
    : IGameQueryHandler<GetBotnetStateQuery, BotnetStateView>
{
    public BotnetStateView Handle(GetBotnetStateQuery query, NullByte.Domain.GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var nodes = state.Botnet.Nodes
            .Select((node, index) => new BotnetNodeView(
                index,
                node.Level,
                node.Ram,
                node.Cores,
                formulas.CalculateNodeProduction(node),
                ToMoney(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Level)),
                ToMoney(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Ram)),
                ToMoney(formulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Cores))))
            .ToImmutableArray();

        return new BotnetStateView(
            nodes.Length,
            formulas.CalculateTotalProduction(state.Botnet),
            ToMoney(formulas.CalculateNodePurchaseCost(state.Botnet.NodeCount)) ?? decimal.MaxValue,
            nodes);
    }

    private static decimal? ToMoney(double? amount)
    {
        if (amount is null) return null;
        if (!double.IsFinite(amount.Value) || amount.Value < 0 || amount.Value > (double)decimal.MaxValue) return null;
        try { return checked((decimal)amount.Value); }
        catch (OverflowException) { return null; }
    }
}