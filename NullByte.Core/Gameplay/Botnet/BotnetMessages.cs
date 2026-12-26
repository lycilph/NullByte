using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Botnet;

public enum BotnetUpgradeKind
{
    Level,
    Ram,
    Cores
}

public sealed record PurchaseBotnetNodeCommand : ICommand<BotnetPurchaseResult>;

/// <summary>Upgrades one node, addressed by its zero-based index.</summary>
public sealed record UpgradeBotnetNodeCommand(int NodeIndex, BotnetUpgradeKind Kind) : ICommand<BotnetPurchaseResult>;

public sealed record BotnetPurchaseResult(int NodeIndex, decimal Cost);

public sealed record GetBotnetQuery : IQuery<BotnetDetailsQueryResult>;

public sealed record BotnetNodePurchased(int NodeIndex, decimal Cost) : GameEvent;

public sealed record BotnetNodeUpgraded(int NodeIndex, BotnetUpgradeKind Kind, decimal Cost) : GameEvent;
