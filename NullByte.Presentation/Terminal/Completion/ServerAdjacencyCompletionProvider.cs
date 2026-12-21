using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Terminal;

public sealed class ServerAdjacencyCompletionProvider : ITerminalCompletionProvider
{
    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            var overview = await context.Game
                .QueryAsync(new GetNetworkOverviewQuery(), cancellationToken)
                .ConfigureAwait(false);
            var current = context.Game.Current.Player.CurrentServer;
            var summary = overview.Servers.FirstOrDefault(server => server.IsCurrent);
            if (summary is null)
                return [];

            return summary.ConnectedDiscoveredServers
                .Where(hostname => !string.Equals(hostname, current, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return [];
        }
    }
}
