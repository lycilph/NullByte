namespace NullByte.Services;

/// <summary>
/// Restores the reserved autosave before the application presents the active game session.
/// A failed restore is returned to the caller so the application can report it and preserve
/// the existing autosave rather than overwriting it with a new game.
/// </summary>
public sealed class AutosaveStartupService(IGameSaveCoordinator saveCoordinator)
{
    public async Task<AutosaveStartupResult> RestoreAsync(CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(saveCoordinator);

        try
        {
            var slots = await saveCoordinator.ListAsync(cancellationToken).ConfigureAwait(false);
            if (!slots.Any(slot => slot.IsAutosave))
                return new AutosaveStartupResult(false, null);

            await saveCoordinator.LoadAsync(
                NullByte.Core.Persistence.Model.GameSaveSlotNames.Autosave,
                cancellationToken).ConfigureAwait(false);
            return new AutosaveStartupResult(true, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Could not restore the autosave. The existing autosave will be preserved: {0}",
                exception);
            return new AutosaveStartupResult(false, exception);
        }
    }
}

public sealed record AutosaveStartupResult(bool Restored, Exception? Error);
