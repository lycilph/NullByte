using System.Collections.Immutable;
using NullByte.Domain;
using NullByte.Domain.Botnets;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Projects only frequently changing values. This factory deliberately does not enumerate
/// the network or virtual file system.
/// </summary>
internal static class GameDynamicViewFactory
{
    public static GameDynamicView Create(
        GameState state,
        IReadOnlyList<ITimedOperation> activeOperations,
        SkillFormulas skillFormulas,
        BotnetFormulas botnetFormulas)
    {
        var operations = activeOperations
            .Select(operation => new GameOperationView(
                operation.Id,
                operation.Type,
                operation.Target,
                operation.Owner,
                operation.Elapsed,
                operation.Duration))
            .OrderBy(operation => operation.Id, StringComparer.Ordinal)
            .ToImmutableArray();

        var skillExperience = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => state.Player.Skills.GetExperience(kind));

        var skillLevels = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => skillFormulas.CalculateLevel(kind, state.Player.Skills.GetExperience(kind)));

        var botnetNodes = state.Botnet.Nodes
            .Select((node, index) => new GameBotnetNodeView(
                index,
                node.Level,
                node.Ram,
                node.Cores,
                botnetFormulas.CalculateNodeProduction(node),
                ToMoney(botnetFormulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Level)),
                ToMoney(botnetFormulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Ram)),
                ToMoney(botnetFormulas.CalculateUpgradeCost(node, BotnetUpgradeKind.Cores)))
            )
            .ToImmutableArray();

        var botnet = new GameBotnetView(
            state.Botnet.NodeCount,
            state.Botnet.TotalEarned,
            botnetFormulas.CalculateTotalProduction(state.Botnet),
            ToMoney(botnetFormulas.CalculateNodePurchaseCost(state.Botnet.NodeCount)) ?? decimal.MaxValue,
            botnetNodes);

        return new GameDynamicView(
            state.Player.Money,
            state.Player.DiscoveredServerCount,
            skillExperience,
            skillLevels,
            operations,
            botnet);
    }

    private static decimal? ToMoney(double? amount)
    {
        if (amount is null) return null;
        if (!double.IsFinite(amount.Value) || amount.Value < 0 || amount.Value > (double)decimal.MaxValue) return null;
        try { return checked((decimal)amount.Value); }
        catch (OverflowException) { return null; }
    }
}
