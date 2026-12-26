using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Economy;

internal static class EconomyFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<EarnMoneyCommand, decimal>(
            new DelegateCommandHandler<EarnMoneyCommand, decimal>(EconomyHandlers.Handle));
        registry.RegisterQuery<GetMoneyQuery, decimal>(
            new DelegateQueryHandler<GetMoneyQuery, decimal>(EconomyHandlers.Handle));
    }
}
