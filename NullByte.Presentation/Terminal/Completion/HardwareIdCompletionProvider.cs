using NullByte.Core.Gameplay.Hardware;

namespace NullByte.Presentation.Terminal;

public sealed class HardwareIdCompletionProvider : ITerminalCompletionProvider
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
            var catalog = await context.Game
                .QueryAsync(new GetHardwareCatalogQuery(), cancellationToken)
                .ConfigureAwait(false);
            return catalog.Offers.IsDefaultOrEmpty
                ? []
                : catalog.Offers.Select(offer => offer.Id).ToArray();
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
