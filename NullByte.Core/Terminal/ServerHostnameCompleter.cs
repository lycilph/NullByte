namespace NullByte.Core.Terminal;

/// <summary>
/// Suggests known server hostnames from the current immutable game snapshot.
/// </summary>
public sealed class ServerHostnameCompleter : ICommandCompleter
{
    public IReadOnlyList<CommandSuggestion> GetCompletions(
        CompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.ArgumentIndex != 0)
            return [];

        return context.GameView.DiscoveredServers
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new CommandSuggestion(
                server.Hostname,
                server.Hostname))
            .ToArray();
    }
}
