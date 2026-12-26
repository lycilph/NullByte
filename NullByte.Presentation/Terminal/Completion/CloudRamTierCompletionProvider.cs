using NullByte.Core.Gameplay.CloudServers;
using System.Globalization;

namespace NullByte.Presentation.Terminal;

public sealed class CloudRamTierCompletionProvider : ITerminalCompletionProvider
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
            return view.RamTiers
                .Select(tier => tier.ToString(CultureInfo.InvariantCulture))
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
