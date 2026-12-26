using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.CloudServers;

internal static class CloudServerFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<PurchaseCloudServerCommand, CloudServerResult>(
            new DelegateCommandHandler<PurchaseCloudServerCommand, CloudServerResult>(CloudServerHandlers.Handle));
        registry.RegisterCommand<UpgradeCloudServerCommand, CloudServerResult>(
            new DelegateCommandHandler<UpgradeCloudServerCommand, CloudServerResult>(CloudServerHandlers.Handle));
        registry.RegisterCommand<RenameCloudServerCommand, CloudServerResult>(
            new DelegateCommandHandler<RenameCloudServerCommand, CloudServerResult>(CloudServerHandlers.Handle));
        registry.RegisterQuery<GetCloudServersQuery, CloudServersQueryResult>(
            new DelegateQueryHandler<GetCloudServersQuery, CloudServersQueryResult>(CloudServerHandlers.Handle));
    }
}
