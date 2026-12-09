namespace NullByte.Core.Gameplay;

public sealed record UpgradeBotnetNodeCommand(int NodeIndex, BotnetUpgradeType UpgradeType) : ICommand<BotnetPurchaseResult>;
