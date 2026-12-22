using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Terminal;

public sealed class StudyCourseCompletionProvider : ITerminalCompletionProvider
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
                .QueryAsync(new GetActivityCatalogQuery(), cancellationToken)
                .ConfigureAwait(false);
            return catalog.Courses.IsDefaultOrEmpty
                ? []
                : catalog.Courses.Select(course => course.Id).ToArray();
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
