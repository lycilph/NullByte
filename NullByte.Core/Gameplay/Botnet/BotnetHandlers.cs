using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Gameplay.Botnet;

internal static class BotnetHandlers
{
    public static CommandResult<BotnetPurchaseResult> Handle(
        PurchaseBotnetNodeCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        _ = command;
        _ = actor;

        var index = context.Botnet.Nodes.Count;
        var cost = BotnetFormulas.NodeCost(index, context.Balance, context.GetAugmentationModifiers());
        if (cost is not { } price)
            return Reject("botnet-cost-out-of-range", "The next node cost exceeds the supported money range.");
        if (context.Player.Money < price)
            return Reject("insufficient-funds", string.Create(CultureInfo.InvariantCulture, $"A new node costs ${price:N2}."));

        context.Player.Money -= price;
        context.Botnet.AddNode();
        context.Emit(new BotnetNodePurchased(index, price));
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(index, price));
    }

    public static CommandResult<BotnetPurchaseResult> Handle(
        UpgradeBotnetNodeCommand command,
        Actor _,
        IGameCommandContext context)
    {
        if (command.NodeIndex < 0 || command.NodeIndex >= context.Botnet.Nodes.Count)
            return Reject("botnet-node-not-found", "There is no such botnet node.");
        if (!Enum.IsDefined(command.Kind))
            return Reject("botnet-upgrade-invalid", "That upgrade type is not supported.");

        var node = context.Botnet.Nodes[command.NodeIndex];
        if (BotnetFormulas.IsMaxed(node, command.Kind, context.Balance))
            return Reject("botnet-upgrade-maxed", "That upgrade is already at its maximum.");
        var cost = BotnetFormulas.UpgradeCost(node, command.Kind, context.Balance, context.GetAugmentationModifiers());
        if (cost is not { } price)
            return Reject("botnet-cost-out-of-range", "That upgrade cost exceeds the supported money range.");
        if (context.Player.Money < price)
            return Reject("insufficient-funds", string.Create(CultureInfo.InvariantCulture, $"That upgrade costs ${price:N2}."));

        context.Player.Money -= price;
        context.Botnet.Upgrade(command.NodeIndex, command.Kind);
        context.Emit(new BotnetNodeUpgraded(command.NodeIndex, command.Kind, price));
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(command.NodeIndex, price));
    }

    public static BotnetDetailsQueryResult Handle(GetBotnetQuery _, IGameQueryContext context)
    {
        var modifiers = context.GetAugmentationModifiers();
        var balance = context.Balance;
        var nodes = context.Botnet.Nodes
            .Select((node, index) => new BotnetNodeQueryResult(
                index,
                node.Level,
                node.Ram,
                node.Cores,
                BotnetFormulas.Production(node, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Level, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Ram, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Cores, balance, modifiers)))
            .ToImmutableArray();
        return new BotnetDetailsQueryResult(
            nodes.Sum(node => node.ProductionPerSecond),
            context.Botnet.TotalEarned,
            BotnetFormulas.NodeCost(nodes.Length, balance, modifiers),
            nodes);
    }

    public static void Advance(IGameUpdateContext context)
    {
        if (context.Botnet.Nodes.Count == 0)
            return;

        // Deliberately silent: passive income emits no per-step events.
        var earned = (decimal)(TotalProduction(context) * context.FixedStep.TotalSeconds);
        context.Player.Money += earned;
        context.Botnet.RecordEarnings(earned);
    }

    public static BotnetView CreateView(IBotnetStateView state, BalanceConfig balance, AugmentationModifiers modifiers) => new(
        state.Nodes.Count,
        state.Nodes.Sum(node => node.Level + int.Log2(node.Ram) + node.Cores - 2),
        state.Nodes.Sum(node => BotnetFormulas.Production(node, balance, modifiers)),
        state.TotalEarned);

    private static double TotalProduction(IGameUpdateContext context) =>
        context.Botnet.Nodes.Sum(node =>
            BotnetFormulas.Production(node, context.Balance, context.GetAugmentationModifiers()));

    private static CommandResult<BotnetPurchaseResult> Reject(string code, string message) =>
        CommandResult<BotnetPurchaseResult>.Rejected(code, message);
}
