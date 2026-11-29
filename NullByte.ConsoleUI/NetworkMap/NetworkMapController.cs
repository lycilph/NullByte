using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>
/// Presents the player's discovered network in the terminal's full-screen view.
/// </summary>
public sealed class NetworkMapController(NetworkService networkService, IGameTerminal terminal)
{
    private const string Footer =
        "H home · C cloud · S server · > current · Arrows pan · PgUp/PgDn scroll · Home reset · Esc close";

    private FullScreenSession? activeSession;

    public void Toggle()
    {
        if (activeSession is { Closed.IsCompleted: false })
        {
            activeSession.Dispose();
            activeSession = null;
            return;
        }

        Open();
    }

    public FullScreenSession Open()
    {
        var snapshot = networkService.GetDiscoveredNetwork();
        var layout = NetworkMapLayout.Create(snapshot);
        var lines = NetworkMapRenderer.Render(layout);
        var currentNode = layout.Nodes.Single(node => node.IsCurrent);
        const int renderMargin = 2;
        var minX = Math.Min(0, layout.Nodes.Min(node => node.X) - renderMargin);
        var minY = Math.Min(0, layout.Nodes.Min(node => node.Y) - renderMargin);
        var focusX = currentNode.X - minX + currentNode.Width / 2;
        var focusY = currentNode.Y - minY + 1;
        var currentServer = snapshot.Servers.Single(server => server.Id == snapshot.CurrentServerId);

        activeSession = terminal.ShowFullScreen(new FullScreenView(
            $"NETWORK MAP  |  {snapshot.Servers.Count} DISCOVERED  |  CURRENT: {currentServer.Hostname}",
            lines,
            Footer,
            focusX,
            focusY));
        return activeSession;
    }
}
