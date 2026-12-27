using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class CompanyIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (catalog.Companies.IsDefaultOrEmpty)
            return [];

        var subcommand = request.PrecedingArguments.Count > 0 ? request.PrecedingArguments[0] : string.Empty;
        if (string.Equals(subcommand, "work", StringComparison.OrdinalIgnoreCase))
        {
            return catalog.Companies
                .Where(company => company.IsEmployed)
                .Select(company => company.Id)
                .ToArray();
        }
        return catalog.Companies.Select(company => company.Id).ToArray();
    }
}
