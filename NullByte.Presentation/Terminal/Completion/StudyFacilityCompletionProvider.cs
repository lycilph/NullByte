using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class StudyFacilityCompletionProvider : ITerminalCompletionProvider
{
    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.PrecedingArguments.Count == 0)
            return [];

        try
        {
            var catalog = await context.Game
                .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
                .ConfigureAwait(false);
            var courseInput = request.PrecedingArguments[0];
            var course = catalog.Courses.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, courseInput, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.Name, courseInput, StringComparison.OrdinalIgnoreCase));
            return course is null || course.Offers.IsDefaultOrEmpty
                ? []
                : course.Offers.Select(offer => offer.FacilityId).ToArray();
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
