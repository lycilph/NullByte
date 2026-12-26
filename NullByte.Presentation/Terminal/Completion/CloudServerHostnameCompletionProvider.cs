using NullByte.Core.Gameplay.CloudServers;

namespace NullByte.Presentation.Terminal;

public sealed class CloudServerHostnameCompletionProvider : ITerminalCompletionProvider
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
            var view = await context.Game
                .QueryAsync(new GetCloudServersQuery(), cancellationToken)
                .ConfigureAwait(false);
            return view.Servers
                .Select(server => server.Hostname)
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
