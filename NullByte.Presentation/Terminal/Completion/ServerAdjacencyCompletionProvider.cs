using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Terminal;

public sealed class ServerAdjacencyCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var overview = await context.Game
            .QueryAsync(new GetNetworkOverviewQuery(), cancellationToken)
            .ConfigureAwait(false);
        var current = context.Game.Current.Player.CurrentServer;
        var summary = overview.Servers.FirstOrDefault(server => server.IsCurrent);
        if (summary is null)
            return [];

        var candidates = new SortedSet<string>(
            summary.ConnectedDiscoveredServers,
            StringComparer.OrdinalIgnoreCase);
        foreach (var server in overview.Servers)
        {
            if (server.HasBackdoor)
                candidates.Add(server.Hostname);
        }
        candidates.Remove(current);
        return candidates.ToArray();
    }
}
