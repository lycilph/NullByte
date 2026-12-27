using NullByte.Core.Gameplay.Augmentations;

namespace NullByte.Presentation.Terminal;

public sealed class AugmentationIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        return catalog.Offers.IsDefaultOrEmpty
            ? []
            : catalog.Offers.Select(offer => offer.Id).ToArray();
    }
}
