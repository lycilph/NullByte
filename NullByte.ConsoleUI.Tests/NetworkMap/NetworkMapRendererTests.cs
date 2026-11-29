using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapRendererTests
{
    [Fact]
    public void Render_ShowsServerNamesTypesCurrentLocationAndConnections()
    {
        var home = new DiscoveredNetworkServer(ServerId.New(), "home", NetworkServerType.Home);
        var cloud = new DiscoveredNetworkServer(ServerId.New(), "cloud-box", NetworkServerType.Cloud);
        var target = new DiscoveredNetworkServer(ServerId.New(), "target", NetworkServerType.Standard);
        var snapshot = new DiscoveredNetworkSnapshot(
            [home, cloud, target],
            [
                new DiscoveredNetworkConnection(home.Id, cloud.Id),
                new DiscoveredNetworkConnection(home.Id, target.Id)
            ],
            home.Id,
            cloud.Id);

        var lines = NetworkMapRenderer.Render(NetworkMapLayout.Create(snapshot));
        var rendered = string.Join(Environment.NewLine, lines);

        Assert.Contains("[ H] home", rendered);
        Assert.Contains("[>C] cloud-box", rendered);
        Assert.Contains("[ S] target", rendered);
        Assert.Contains('-', rendered);
    }

    [Fact]
    public void Render_ReturnsEmptyOutputForAnEmptyLayout()
    {
        var layout = new NetworkMapLayout([], [], 0, 0);

        Assert.Empty(NetworkMapRenderer.Render(layout));
    }

    [Fact]
    public void Render_HandlesConnectionsWithinTheSameLayer()
    {
        var home = new DiscoveredNetworkServer(ServerId.New(), "home", NetworkServerType.Home);
        var alpha = new DiscoveredNetworkServer(ServerId.New(), "alpha", NetworkServerType.Standard);
        var beta = new DiscoveredNetworkServer(ServerId.New(), "beta", NetworkServerType.Standard);
        var snapshot = new DiscoveredNetworkSnapshot(
            [home, alpha, beta],
            [
                new DiscoveredNetworkConnection(home.Id, alpha.Id),
                new DiscoveredNetworkConnection(home.Id, beta.Id),
                new DiscoveredNetworkConnection(alpha.Id, beta.Id)
            ],
            home.Id,
            home.Id);

        var lines = NetworkMapRenderer.Render(NetworkMapLayout.Create(snapshot));

        Assert.Contains(lines, line => line.Contains('|'));
        Assert.Contains(lines, line => line.Contains('+'));
    }
}
