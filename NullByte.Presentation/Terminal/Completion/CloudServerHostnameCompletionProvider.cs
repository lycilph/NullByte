using NullByte.Core.Gameplay.CloudServers;

namespace NullByte.Presentation.Terminal;

public sealed class CloudServerHostnameCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var view = await context.Game
            .QueryAsync(new GetCloudServersQuery(), cancellationToken)
            .ConfigureAwait(false);
        return view.Servers
            .Select(server => server.Hostname)
            .ToArray();
    }
}
