using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.ViewModels.Workspace;

public partial class NetworkMapViewModel : ObservableObject
{
    private readonly IGameSession session;
    public NetworkMapViewModel(IGameSession session) { this.session = session ?? throw new ArgumentNullException(nameof(session)); _ = RefreshAsync(); }
    public ObservableCollection<NetworkMapNodeViewModel> Servers { get; } = [];
    [ObservableProperty] public partial string Status { get; set; } = "Network topology unavailable.";
    [ObservableProperty] public partial bool IsUnlocked { get; set; }

    public async Task RefreshAsync()
    {
        var game = session.Current;
        if (game is not IGameQueries queries) return;
        try
        {
            var catalog = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            var unlocked = catalog.Any(program => program.Id == "network-map" && program.IsOwned);
            var map = await queries.QueryAsync(new GetNetworkOverviewQuery()).ConfigureAwait(false);
            if (!ReferenceEquals(game, session.Current)) return;
            await (System.Windows.Application.Current?.Dispatcher ?? System.Windows.Threading.Dispatcher.CurrentDispatcher).InvokeAsync(() =>
            {
                IsUnlocked = unlocked;
                Servers.Clear();
                var hostnames = map.DiscoveredServers.ToDictionary(server => server.Id, server => server.Hostname);
                if (unlocked)
                {
                    foreach (var server in map.DiscoveredServers)
                        Servers.Add(new NetworkMapNodeViewModel(server.Hostname, server.IsCurrent, server.HasRootAccess, server.HasBackdoor,
                            $"{server.OpenedPortCount}/{server.RequiredPortCount} ports", string.Join(", ", server.ConnectedDiscoveredServerIds.Select(id => hostnames.TryGetValue(id, out var hostname) ? hostname : id.ToString()))));
                    Status = $"{map.DiscoveredServerCount} discovered servers.";
                }
                else Status = "Purchase Network Map Software on the Dark Web to access this page.";
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException) { Status = exception.Message; }
    }
}

public sealed record NetworkMapNodeViewModel(string Hostname, bool IsCurrent, bool HasRootAccess, bool HasBackdoor, string Ports, string ConnectedServerIds);
