using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Terminal;

public sealed class DiscoveredServerCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var overview = await context.Game
            .QueryAsync(new GetNetworkOverviewQuery(), cancellationToken)
            .ConfigureAwait(false);
        return overview.Servers
            .Select(server => server.Hostname)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
