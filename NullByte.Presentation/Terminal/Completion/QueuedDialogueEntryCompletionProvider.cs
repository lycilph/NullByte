namespace NullByte.Presentation.Terminal;

public sealed class QueuedDialogueEntryCompletionProvider : GuardedCompletionProvider
{
    protected override Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var scenes = context.Game.Current.Narrative.QueuedDialogueScenes;
        IReadOnlyList<string> candidates = scenes.IsDefaultOrEmpty
            ? []
            : scenes.Select(scene => scene.EntryId).ToArray();
        return Task.FromResult(candidates);
    }
}
