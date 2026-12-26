using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Factions;

internal static class FactionFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<JoinFactionCommand, string>(
            new DelegateCommandHandler<JoinFactionCommand, string>(FactionHandlers.Handle));
        registry.RegisterCommand<StartFactionWorkCommand, FactionWorkStartResult>(
            new DelegateCommandHandler<StartFactionWorkCommand, FactionWorkStartResult>(FactionHandlers.Handle));
        registry.RegisterQuery<GetFactionsQuery, FactionsQueryResult>(
            new DelegateQueryHandler<GetFactionsQuery, FactionsQueryResult>(FactionHandlers.Handle));
    }
}
