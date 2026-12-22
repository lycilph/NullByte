namespace NullByte.Presentation.Terminal;

public sealed class DialogueActionCompletionProvider : ITerminalCompletionProvider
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
            if (request.PrecedingArguments.Count == 0)
                return Task.FromResult<IReadOnlyList<string>>([]);

            var entryId = request.PrecedingArguments[0];
            var scene = context.Game.Current.Narrative.QueuedDialogueScenes.FirstOrDefault(item =>
                string.Equals(item.EntryId, entryId, StringComparison.OrdinalIgnoreCase));
            if (scene is null)
                return Task.FromResult<IReadOnlyList<string>>([]);

            var candidates = new List<string>(
                scene.Replies.IsDefault ? 1 : scene.Replies.Length + 1);
            if (!scene.Replies.IsDefaultOrEmpty)
                candidates.AddRange(scene.Replies.Select(reply => reply.Id));
            if (scene.CanComplete)
                candidates.Add("complete");
            return Task.FromResult<IReadOnlyList<string>>(candidates);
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
