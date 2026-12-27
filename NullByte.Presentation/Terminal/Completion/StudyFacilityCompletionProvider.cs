using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class StudyFacilityCompletionProvider : GuardedCompletionProvider
{
    private readonly FacilityKind kind;

    public StudyFacilityCompletionProvider(FacilityKind kind = FacilityKind.University)
    {
        this.kind = kind;
    }

    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PrecedingArguments.Count == 0)
            return [];

        var catalog = await context.Game
            .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        var courseInput = request.PrecedingArguments[0];
        var course = catalog.Courses.FirstOrDefault(candidate =>
            candidate.Kind == kind &&
            (string.Equals(candidate.Id, courseInput, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(candidate.Name, courseInput, StringComparison.OrdinalIgnoreCase)));
        return course is null || course.Offers.IsDefaultOrEmpty
            ? []
            : course.Offers.Select(offer => offer.FacilityId).ToArray();
    }
}
