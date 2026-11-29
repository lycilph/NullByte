using NullByte.ConsoleUI.NetworkMap;
using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Tests.NetworkMap;

public sealed class NetworkMapRendererTests
{
    [Fact]
    public void Render_ShowsNamesTypesCurrentLocationAndConnections()
    {
        var home = new DiscoveredNetworkServer(ServerId.New(), "home", NetworkServerType.Home);
        var cloud = new DiscoveredNetworkServer(ServerId.New(), "cloud-box", NetworkServerType.Cloud);
        var target = new DiscoveredNetworkServer(ServerId.New(), "target", NetworkServerType.Standard);
        var snapshot = new DiscoveredNetworkSnapshot(
            [home, cloud, target],
            [new(home.Id, cloud.Id), new(home.Id, target.Id)],
            home.Id, cloud.Id);

        var lines = NetworkMapRenderer.Render(NetworkMapLayout.Create(snapshot));
        var rendered = string.Join(Environment.NewLine, lines);

        Assert.Contains("[ H] home", rendered);
        Assert.Contains("[>C] cloud-box", rendered);
        Assert.Contains("[ S] target", rendered);
        Assert.Contains(lines, line => line.Contains('-') || line.Contains('/') || line.Contains('\\'));
        Assert.DoesNotContain(lines, line => line.Contains('\0'));
    }

    [Fact]
    public void Render_TrimsUnusedCanvasSpaceAroundTheGraph()
    {
        var home = new NetworkMapNode(ServerId.New(), "home", NetworkServerType.Home, true, true, 0, 50, 40, 10);
        var server = new NetworkMapNode(ServerId.New(), "server", NetworkServerType.Standard, false, false, 1, 70, 50, 12);
        var layout = new NetworkMapLayout([home, server], [], Width: 100, Height: 80);

        var lines = NetworkMapRenderer.Render(layout);

        Assert.Contains(lines, line => line.Contains("[>H] home", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("[ S] server", StringComparison.Ordinal));
        Assert.True(lines.Count < 20, $"Expected a tightly bounded canvas, got {lines.Count} rows.");
        Assert.True(lines.Max(line => line.Length) < 40, "Expected unused leading canvas space to be trimmed.");
    }

    [Fact]
    public void Render_ReturnsEmptyOutputForAnEmptyLayout()
        => Assert.Empty(NetworkMapRenderer.Render(new NetworkMapLayout([], [], 0, 0)));

    [Fact]
    public void Render_DrawsConnectionsBetweenServersOnTheSameRing()
    {
        var home = new DiscoveredNetworkServer(ServerId.New(), "home", NetworkServerType.Home);
        var alpha = new DiscoveredNetworkServer(ServerId.New(), "alpha", NetworkServerType.Standard);
        var beta = new DiscoveredNetworkServer(ServerId.New(), "beta", NetworkServerType.Standard);
        var snapshot = new DiscoveredNetworkSnapshot([home, alpha, beta],
            [new(home.Id, alpha.Id), new(home.Id, beta.Id), new(alpha.Id, beta.Id)],
            home.Id, home.Id);

        var lines = NetworkMapRenderer.Render(NetworkMapLayout.Create(snapshot));
        Assert.Contains(lines, line => line.Contains('|') || line.Contains('/') || line.Contains('\\'));
        Assert.DoesNotContain(lines, line => line.Contains('\0'));
    }

    [Fact]
    public void Render_ProducesOnlyPrintableCanvasCharacters()
    {
        var home = new DiscoveredNetworkServer(ServerId.New(), "home", NetworkServerType.Home);
        var servers = Enumerable.Range(0, 12)
            .Select(index => new DiscoveredNetworkServer(ServerId.New(), $"node-{index:00}", NetworkServerType.Standard))
            .ToArray();
        var connections = servers.Select(server => new DiscoveredNetworkConnection(home.Id, server.Id))
            .Concat(servers.Take(6).Select((server, index) => new DiscoveredNetworkConnection(server.Id, servers[(index + 1) % servers.Length].Id)))
            .ToArray();
        var snapshot = new DiscoveredNetworkSnapshot([home, .. servers], connections, home.Id, home.Id);

        var lines = NetworkMapRenderer.Render(NetworkMapLayout.Create(snapshot));

        Assert.All(lines, line => Assert.DoesNotContain('\0', line));
        Assert.All(lines, line => Assert.All(line, character => Assert.True(!char.IsControl(character))));
    }
}
