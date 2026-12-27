using NullByte.Presentation.Persistence;

namespace NullByte.Presentation.Terminal;

public sealed class SaveSlotCompletionProvider : GuardedCompletionProvider
{
    private readonly bool includeAutosave;

    public SaveSlotCompletionProvider(bool includeAutosave = true)
    {
        this.includeAutosave = includeAutosave;
    }

    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (context.Saves is null)
            return [];

        var slots = await context.Saves.ListSlotsAsync(cancellationToken).ConfigureAwait(false);
        return includeAutosave
            ? slots
            : slots
                .Where(slot => !SaveGameService.IsReservedSlotName(slot))
                .ToArray();
    }
}
