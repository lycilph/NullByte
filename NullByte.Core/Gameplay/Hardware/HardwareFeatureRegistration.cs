using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Hardware;

internal static class HardwareFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<PurchaseHardwareCommand, HardwarePurchaseResult>(
            new DelegateCommandHandler<PurchaseHardwareCommand, HardwarePurchaseResult>(HardwareHandlers.Handle));
        registry.RegisterQuery<GetHardwareCatalogQuery, HardwareCatalogQueryResult>(
            new DelegateQueryHandler<GetHardwareCatalogQuery, HardwareCatalogQueryResult>(HardwareHandlers.Handle));
    }
}
