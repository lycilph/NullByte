using NullByte.Core.Gameplay.Programs;

namespace NullByte.Presentation.Terminal;

public sealed class ProgramIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetProgramCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        return catalog.Offers.IsDefaultOrEmpty
            ? []
            : catalog.Offers.Select(offer => offer.Id).ToArray();
    }
}
