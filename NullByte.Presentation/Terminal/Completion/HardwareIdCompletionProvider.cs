using NullByte.Core.Gameplay.Hardware;

namespace NullByte.Presentation.Terminal;

public sealed class HardwareIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetHardwareCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        return catalog.Offers.IsDefaultOrEmpty
            ? []
            : catalog.Offers.Select(offer => offer.Id).ToArray();
    }
}
