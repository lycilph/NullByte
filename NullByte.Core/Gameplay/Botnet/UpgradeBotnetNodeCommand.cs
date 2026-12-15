namespace NullByte.Core.Gameplay.Botnet;

public sealed record UpgradeBotnetNodeCommand(int NodeIndex, BotnetUpgradeType UpgradeType) : ICommand<BotnetPurchaseResult>;
