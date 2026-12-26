using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Network;

internal static class NetworkFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<AnalyzeCommand, AnalyzeStartResult>(
            new DelegateCommandHandler<AnalyzeCommand, AnalyzeStartResult>(NetworkHandlers.Handle));
        registry.RegisterCommand<ScanCommand, ScanResult>(
            new DelegateCommandHandler<ScanCommand, ScanResult>(NetworkHandlers.Handle));
        registry.RegisterCommand<ConnectCommand, string>(
            new DelegateCommandHandler<ConnectCommand, string>(NetworkHandlers.Handle));
        registry.RegisterCommand<HomeCommand, string>(
            new DelegateCommandHandler<HomeCommand, string>(NetworkHandlers.Handle));
        registry.RegisterCommand<NukeCommand, NukeResult>(
            new DelegateCommandHandler<NukeCommand, NukeResult>(NetworkHandlers.Handle));
        registry.RegisterQuery<GetNetworkOverviewQuery, NetworkOverviewView>(
            new DelegateQueryHandler<GetNetworkOverviewQuery, NetworkOverviewView>(NetworkHandlers.Handle));
        registry.RegisterQuery<GetServerDetailsQuery, ServerDetailsView?>(
            new DelegateQueryHandler<GetServerDetailsQuery, ServerDetailsView?>(NetworkHandlers.Handle));
    }
}
