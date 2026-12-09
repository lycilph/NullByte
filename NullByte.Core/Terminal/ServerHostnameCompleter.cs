using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Core.Terminal;

/// <summary>Suggests discovered server hostnames through an on-demand network query.</summary>
public sealed class ServerHostnameCompleter : ICommandCompleter
{
    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.ArgumentIndex != 0)
            return [];

        var network = await context.Queries.QueryAsync(
            new GetNetworkOverviewQuery(),
            context.CancellationToken).ConfigureAwait(false);

        return network.DiscoveredServers
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new CommandSuggestion(server.Hostname, server.Hostname))
            .ToArray();
    }
}
