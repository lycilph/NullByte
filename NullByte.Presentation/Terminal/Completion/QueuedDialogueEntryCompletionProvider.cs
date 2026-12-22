namespace NullByte.Presentation.Terminal;

public sealed class QueuedDialogueEntryCompletionProvider : ITerminalCompletionProvider
{
    public Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            var scenes = context.Game.Current.Narrative.QueuedDialogueScenes;
            IReadOnlyList<string> candidates = scenes.IsDefaultOrEmpty
                ? []
                : scenes.Select(scene => scene.EntryId).ToArray();
            return Task.FromResult(candidates);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }
}
