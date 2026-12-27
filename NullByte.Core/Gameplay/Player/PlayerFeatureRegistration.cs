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
        registry.RegisterCommand<RecordStatusInspectedCommand, bool>(
            new DelegateCommandHandler<RecordStatusInspectedCommand, bool>(PlayerHandlers.Handle));
        registry.RegisterQuery<GetPlayerProfileQuery, PlayerProfileQueryResult>(
            new DelegateQueryHandler<GetPlayerProfileQuery, PlayerProfileQueryResult>(PlayerHandlers.Handle));
        registry.RegisterQuery<GetMoneyQuery, decimal>(
            new DelegateQueryHandler<GetMoneyQuery, decimal>(PlayerHandlers.Handle));
    }
}
