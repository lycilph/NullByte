using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Botnet;

internal static class BotnetFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<PurchaseBotnetNodeCommand, BotnetPurchaseResult>(
            new DelegateCommandHandler<PurchaseBotnetNodeCommand, BotnetPurchaseResult>(BotnetHandlers.Handle));
        registry.RegisterCommand<UpgradeBotnetNodeCommand, BotnetPurchaseResult>(
            new DelegateCommandHandler<UpgradeBotnetNodeCommand, BotnetPurchaseResult>(BotnetHandlers.Handle));
        registry.RegisterQuery<GetBotnetQuery, BotnetDetailsQueryResult>(
            new DelegateQueryHandler<GetBotnetQuery, BotnetDetailsQueryResult>(BotnetHandlers.Handle));
        registry.RegisterUpdate(new BotnetUpdateHandler(), 300);
    }
}
