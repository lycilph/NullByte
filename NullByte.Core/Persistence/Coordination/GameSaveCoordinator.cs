using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;

namespace NullByte.Core.Persistence.Coordination;

/// <summary>
/// Coordinates save capture, slot storage, restoration and active-session replacement.
/// The current session is not touched until a complete replacement runtime has been built.
/// </summary>
public sealed class GameSaveCoordinator : IGameSaveCoordinator
{
    private readonly IGameSession session;
    private readonly IGameFactory gameFactory;
    private readonly IGameSaveSlotStore saveStore;
    private readonly GameSaveRestorer restorer;
    private readonly IGameContentIdentityProvider contentIdentityProvider;
    private readonly SemaphoreSlim operationLock = new(1, 1);

    public GameSaveCoordinator(
        IGameSession session,
        IGameFactory gameFactory,
        IGameSaveSlotStore saveStore,
        GameSaveRestorer restorer,
        IGameContentIdentityProvider contentIdentityProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(gameFactory);
        ArgumentNullException.ThrowIfNull(saveStore);
        ArgumentNullException.ThrowIfNull(restorer);
        ArgumentNullException.ThrowIfNull(contentIdentityProvider);

        this.session = session;
        this.gameFactory = gameFactory;
        this.saveStore = saveStore;
        this.restorer = restorer;
        this.contentIdentityProvider = contentIdentityProvider;
    }

    public Task SaveAsync(string slotName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotName);
        if (string.Equals(slotName.Trim(), GameSaveSlotNames.Autosave, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The autosave slot is reserved for automatic saves.", nameof(slotName));
        }

        return SaveToSlotAsync(slotName, cancellationToken);
    }

    public Task AutosaveAsync(CancellationToken cancellationToken = default) =>
        SaveToSlotAsync(GameSaveSlotNames.Autosave, cancellationToken);

    public async Task StartNewGameAsync(CancellationToken cancellationToken = default)
    {
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        IGame? replacement = null;
        try
        {
            replacement = gameFactory.CreateNewGame();
            if (replacement is not IGameSaveSnapshotSource snapshotSource)
            {
                throw new InvalidOperationException(
                    "The new game runtime does not support save snapshot capture.");
            }

            var contentIdentity = contentIdentityProvider.Load();
            var snapshot = await snapshotSource.CaptureSaveSnapshotAsync(
                contentIdentity.Id,
                contentIdentity.Version,
                cancellationToken).ConfigureAwait(false);

            // Replace the autosave before committing the new session. If writing fails,
            // the current game remains active and its previous autosave is preserved.
            await saveStore.SaveAsync(
                GameSaveSlotNames.Autosave,
                snapshot,
                cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            await session.ReplaceAsync(replacement).ConfigureAwait(false);
            replacement = null;
        }
        finally
        {
            if (replacement is not null && !ReferenceEquals(session.Current, replacement))
                await replacement.DisposeAsync().ConfigureAwait(false);

            operationLock.Release();
        }
    }

    public async Task LoadAsync(string slotName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotName);
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        IGame? replacement = null;
        try
        {
            var snapshot = await saveStore.LoadAsync(slotName, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var contentIdentity = contentIdentityProvider.Load();
            var restoredState = restorer.Restore(
                snapshot,
                contentIdentity.Id,
                contentIdentity.Version);

            replacement = gameFactory.CreateRestoredGame(restoredState);
            cancellationToken.ThrowIfCancellationRequested();
            await session.ReplaceAsync(replacement).ConfigureAwait(false);
            replacement = null;
        }
        finally
        {
            if (replacement is not null && !ReferenceEquals(session.Current, replacement))
                await replacement.DisposeAsync().ConfigureAwait(false);

            operationLock.Release();
        }
    }

    public async Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await saveStore.ListAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationLock.Release();
        }
    }

    public async Task DeleteAsync(string slotName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotName);
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await saveStore.DeleteAsync(slotName, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationLock.Release();
        }
    }

    private async Task SaveToSlotAsync(string slotName, CancellationToken cancellationToken)
    {
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var game = session.Current;
            if (game is not IGameSaveSnapshotSource snapshotSource)
            {
                throw new InvalidOperationException(
                    "The active game runtime does not support save snapshot capture.");
            }

            var contentIdentity = contentIdentityProvider.Load();
            var snapshot = await snapshotSource.CaptureSaveSnapshotAsync(
                contentIdentity.Id,
                contentIdentity.Version,
                cancellationToken).ConfigureAwait(false);

            await saveStore.SaveAsync(slotName, snapshot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationLock.Release();
        }
    }
}
