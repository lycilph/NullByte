using NullByte.Core.GameRuntime.Views;

namespace NullByte.Core.Terminal;

/// <summary>
/// Suggests known server hostnames from the current immutable game snapshot.
/// </summary>
public sealed class ServerHostnameTerminalCommandCompleter : ITerminalCommandCompleter
{
    public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
        TerminalCommandCompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.GameView.Servers
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new TerminalCommandSuggestion(
                server.Hostname,
                server.Hostname))
            .ToArray();
    }
}
