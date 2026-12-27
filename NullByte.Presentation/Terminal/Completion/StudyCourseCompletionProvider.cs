using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class StudyCourseCompletionProvider : GuardedCompletionProvider
{
    private readonly FacilityKind kind;

    public StudyCourseCompletionProvider(FacilityKind kind = FacilityKind.University)
    {
        this.kind = kind;
    }

    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var catalog = await context.Game
            .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        return catalog.Courses.IsDefaultOrEmpty
            ? []
            : catalog.Courses
                .Where(course => course.Kind == kind)
                .Select(course => course.Id)
                .ToArray();
    }
}
