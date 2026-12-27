using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class CompanyCareerCompletionProvider : ITerminalCompletionProvider
{
    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.PrecedingArguments.Count < 2)
            return [];

        var companyInput = request.PrecedingArguments[1];
        try
        {
            var catalog = await context.Game
                .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
                .ConfigureAwait(false);
            var company = catalog.Companies.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, companyInput, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.Name, companyInput, StringComparison.OrdinalIgnoreCase));
            return company is null || company.Careers.IsDefaultOrEmpty || company.Careers.Length < 2
                ? []
                : company.Careers.Select(career => career.Id).ToArray();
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
