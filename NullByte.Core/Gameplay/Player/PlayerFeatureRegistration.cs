using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Player;

internal static class PlayerFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<SetHackingLevelCommand, SetHackingLevelResult>(
            new DelegateCommandHandler<SetHackingLevelCommand, SetHackingLevelResult>(PlayerHandlers.Handle));
        registry.RegisterCommand<EarnMoneyCommand, decimal>(
            new DelegateCommandHandler<EarnMoneyCommand, decimal>(PlayerHandlers.Handle));
        registry.RegisterQuery<GetPlayerProfileQuery, PlayerProfileView>(
            new DelegateQueryHandler<GetPlayerProfileQuery, PlayerProfileView>(PlayerHandlers.Handle));
        registry.RegisterQuery<GetMoneyQuery, decimal>(
            new DelegateQueryHandler<GetMoneyQuery, decimal>(PlayerHandlers.Handle));
    }
}
