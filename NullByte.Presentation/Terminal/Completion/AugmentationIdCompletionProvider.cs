using NullByte.Core.Gameplay.Augmentations;

namespace NullByte.Presentation.Terminal;

public sealed class AugmentationIdCompletionProvider : ITerminalCompletionProvider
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
                .QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken)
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
