using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain.Botnet;

namespace NullByte.Core.Gameplay;

public sealed record UpgradeBotnetNodeCommand(int NodeIndex, BotnetUpgradeKind UpgradeKind) : ICommand<BotnetPurchaseResult>;
