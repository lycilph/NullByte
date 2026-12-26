using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Programs;

internal static class ProgramFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<PurchaseProgramCommand, ProgramPurchaseResult>(
            new DelegateCommandHandler<PurchaseProgramCommand, ProgramPurchaseResult>(ProgramHandlers.Handle));
        registry.RegisterCommand<OpenServerPortCommand, OpenServerPortResult>(
            new DelegateCommandHandler<OpenServerPortCommand, OpenServerPortResult>(ProgramHandlers.Handle));
        registry.RegisterQuery<GetProgramCatalogQuery, ProgramCatalogQueryResult>(
            new DelegateQueryHandler<GetProgramCatalogQuery, ProgramCatalogQueryResult>(ProgramHandlers.Handle));
    }
}
