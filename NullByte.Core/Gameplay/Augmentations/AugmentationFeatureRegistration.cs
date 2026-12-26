using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Augmentations;

internal static class AugmentationFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<PurchaseAugmentationCommand, AugmentationPurchaseResult>(
            new DelegateCommandHandler<PurchaseAugmentationCommand, AugmentationPurchaseResult>(AugmentationHandlers.Handle));
        registry.RegisterCommand<InstallAugmentationsCommand, AugmentationInstallResult>(
            new DelegateCommandHandler<InstallAugmentationsCommand, AugmentationInstallResult>(AugmentationHandlers.Handle));
        registry.RegisterQuery<GetAugmentationCatalogQuery, AugmentationCatalogQueryResult>(
            new DelegateQueryHandler<GetAugmentationCatalogQuery, AugmentationCatalogQueryResult>(AugmentationHandlers.Handle));
    }
}
