using NullByte.Presentation.Persistence;

namespace NullByte.Presentation.Terminal;

public sealed class SaveSlotCompletionProvider : ITerminalCompletionProvider
{
    private readonly bool includeAutosave;

    public SaveSlotCompletionProvider(bool includeAutosave = true)
    {
        this.includeAutosave = includeAutosave;
    }

    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (context.Saves is null)
            return [];

        try
        {
            var slots = await context.Saves.ListSlotsAsync(cancellationToken).ConfigureAwait(false);
            return includeAutosave
                ? slots
                : slots
                    .Where(slot => !SaveGameService.IsReservedSlotName(slot))
                    .ToArray();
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
