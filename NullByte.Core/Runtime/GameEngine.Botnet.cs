using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<BotnetPurchaseResult> Handle(PurchaseBotnetNodeCommand command, Actor actor)
    {
        var index = state.Botnet.Nodes.Count;
        var cost = BotnetFormulas.NodeCost(index, state.Balance, state.GetAugmentationModifiers());
        if (cost is not { } price)
            return RejectBotnet("botnet-cost-out-of-range", "The next node cost exceeds the supported money range.");
        if (state.Player.Money < price)
            return RejectBotnet("insufficient-funds", string.Create(CultureInfo.InvariantCulture, $"A new node costs ${price:N2}."));

        state.Player.Money -= price;
        state.Botnet.AddNode();
        Emit(new BotnetNodePurchased(index, price));
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(index, price));
    }

    private CommandResult<BotnetPurchaseResult> Handle(UpgradeBotnetNodeCommand command, Actor actor)
    {
        if (command.NodeIndex < 0 || command.NodeIndex >= state.Botnet.Nodes.Count)
            return RejectBotnet("botnet-node-not-found", "There is no such botnet node.");
        if (!Enum.IsDefined(command.Kind))
            return RejectBotnet("botnet-upgrade-invalid", "That upgrade type is not supported.");

        var node = state.Botnet.Nodes[command.NodeIndex];
        if (BotnetFormulas.IsMaxed(node, command.Kind, state.Balance))
            return RejectBotnet("botnet-upgrade-maxed", "That upgrade is already at its maximum.");
        var cost = BotnetFormulas.UpgradeCost(node, command.Kind, state.Balance, state.GetAugmentationModifiers());
        if (cost is not { } price)
            return RejectBotnet("botnet-cost-out-of-range", "That upgrade cost exceeds the supported money range.");
        if (state.Player.Money < price)
            return RejectBotnet("insufficient-funds", string.Create(CultureInfo.InvariantCulture, $"That upgrade costs ${price:N2}."));

        state.Player.Money -= price;
        state.Botnet.Upgrade(command.NodeIndex, command.Kind);
        Emit(new BotnetNodeUpgraded(command.NodeIndex, command.Kind, price));
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(command.NodeIndex, price));
    }

    private BotnetDetailsView Handle(GetBotnetQuery query)
    {
        var modifiers = state.GetAugmentationModifiers();
        var balance = state.Balance;
        var nodes = state.Botnet.Nodes
            .Select((node, index) => new BotnetNodeView(
                index,
                node.Level,
                node.Ram,
                node.Cores,
                BotnetFormulas.Production(node, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Level, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Ram, balance, modifiers),
                BotnetFormulas.UpgradeCost(node, BotnetUpgradeKind.Cores, balance, modifiers)))
            .ToImmutableArray();
        return new BotnetDetailsView(
            nodes.Sum(node => node.ProductionPerSecond),
            state.Botnet.TotalEarned,
            BotnetFormulas.NodeCost(nodes.Length, balance, modifiers),
            nodes);
    }

    private void AdvanceBotnet(TimeSpan fixedStep)
    {
        if (state.Botnet.Nodes.Count == 0)
            return;

        // Deliberately silent: passive income emits no per-step events.
        var earned = (decimal)(TotalBotnetProduction(state, state.GetAugmentationModifiers()) * fixedStep.TotalSeconds);
        state.Player.Money += earned;
        state.Botnet.RecordEarnings(earned);
    }

    private static double TotalBotnetProduction(GameState state, AugmentationModifiers modifiers) =>
        state.Botnet.Nodes.Sum(node => BotnetFormulas.Production(node, state.Balance, modifiers));

    private static BotnetView CreateBotnetView(GameState state, AugmentationModifiers modifiers) => new(
        state.Botnet.Nodes.Count,
        state.Botnet.Nodes.Sum(node => node.Level + int.Log2(node.Ram) + node.Cores - 2),
        TotalBotnetProduction(state, modifiers),
        state.Botnet.TotalEarned);

    private static CommandResult<BotnetPurchaseResult> RejectBotnet(string code, string message) =>
        CommandResult<BotnetPurchaseResult>.Rejected(code, message);
}
