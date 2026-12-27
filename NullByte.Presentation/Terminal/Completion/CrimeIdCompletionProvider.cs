using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class CrimeIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        return catalog.Crimes.IsDefaultOrEmpty
            ? []
            : catalog.Crimes.Select(crime => crime.Id).ToArray();
    }
}
