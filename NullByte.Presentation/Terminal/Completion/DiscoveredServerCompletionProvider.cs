using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Terminal;

public sealed class DiscoveredServerCompletionProvider : ITerminalCompletionProvider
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
            return overview.Servers
                .Select(server => server.Hostname)
                .Order(StringComparer.OrdinalIgnoreCase)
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
