using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;

namespace NullByte.Presentation.Terminal;

public sealed class ServerPortCompletionProvider : ITerminalCompletionProvider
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
            var profile = await context.Game
                .QueryAsync(new GetPlayerProfileQuery(), cancellationToken)
                .ConfigureAwait(false);
            var details = await context.Game
                .QueryAsync(new GetServerDetailsQuery(profile.CurrentServer), cancellationToken)
                .ConfigureAwait(false);
            if (details is null || details.SupportedPorts.IsDefaultOrEmpty)
                return [];

            var openPorts = details.OpenPorts.IsDefault ? [] : details.OpenPorts;
            return details.SupportedPorts
                .Where(port => !openPorts.Contains(port))
                .Select(port => port.ToString().ToLowerInvariant())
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
