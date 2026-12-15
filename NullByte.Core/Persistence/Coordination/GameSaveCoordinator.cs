using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.Scripting;
using NullByte.Core.Narrative;
using NullByte.Core.Persistence.Contracts;
using System.Collections.Immutable;
using NullByte.Domain.Progression;

namespace NullByte.Core.Persistence.Coordination;

/// <summary>
/// Coordinates save capture, slot storage, restoration and active-session replacement.
/// The current session is not touched until a complete replacement runtime has been built.
/// Running script processes are saved as launch records and started anew after a load.
/// </summary>
public sealed class GameSaveCoordinator : IGameSaveCoordinator
{
    private readonly IGameSession session;
    private readonly IGameFactory gameFactory;
    private readonly IGameSaveSlotStore saveStore;
    private readonly GameSaveRestorer restorer;
    private readonly IGameContentIdentityProvider contentIdentityProvider;
    private readonly IScriptProcessPersistence? scriptProcesses;
    private readonly double favorReputationBase;
    private readonly double favorReputationGrowth;
    private readonly SemaphoreSlim operationLock = new(1, 1);

    public GameSaveCoordinator(
        IGameSession session,
        IGameFactory gameFactory,
        IGameSaveSlotStore saveStore,
        GameSaveRestorer restorer,
        IGameContentIdentityProvider contentIdentityProvider,
        IBalanceConfigProvider? balanceConfigProvider = null,
        IScriptProcessPersistence? scriptProcesses = null)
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
        this.scriptProcesses = scriptProcesses;
        var balanceValues = balanceConfigProvider?.Load().Values;
        favorReputationBase = balanceValues?.GetValueOrDefault("favorReputationBase") ?? 500.0;
        favorReputationGrowth = balanceValues?.GetValueOrDefault("favorReputationGrowth") ?? 1.02;
        if (!double.IsFinite(favorReputationBase) || favorReputationBase <= 0 ||
            !double.IsFinite(favorReputationGrowth) || favorReputationGrowth <= 1)
            throw new InvalidDataException("Favor conversion balance values must be finite and positive.");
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

    public async Task StartNewGameAsync(NewGameMode mode, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        IGame? replacement = null;
        try
        {
            var progressionMode = mode switch
            {
                NewGameMode.Tutorial => ProgressionMode.Tutorial,
                NewGameMode.Freeplay => ProgressionMode.Freeplay,
                _ => throw new ArgumentOutOfRangeException(nameof(mode))
            };
            replacement = gameFactory.CreateNewGame(progressionMode);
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

    public async Task PrestigeAsync(CancellationToken cancellationToken = default)
    {
        await operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        IGame? baselineGame = null;
        IGame? replacement = null;
        try
        {
            var currentGame = session.Current;
            if (currentGame is not IGameSaveSnapshotSource currentSource)
                throw new InvalidOperationException("The active game runtime does not support save snapshot capture.");

            var identity = contentIdentityProvider.Load();
            var current = await currentSource.CaptureSaveSnapshotAsync(
                identity.Id, identity.Version, cancellationToken).ConfigureAwait(false);
            if (current.QueuedAugmentations.IsDefaultOrEmpty)
                throw new InvalidOperationException("Purchase at least one augmentation before installing augmentations.");

            if (!Enum.TryParse<ProgressionMode>(current.ProgressionMode, ignoreCase: false, out var progressionMode) ||
                !Enum.IsDefined(progressionMode))
            {
                throw new GameSaveRestoreException(
                    $"The save contains an unknown progression mode '{current.ProgressionMode}'.");
            }

            // Build from a fresh authored game in the existing mode so money, skills,
            // employment, network progress, activities and botnet state reset without
            // changing a Freeplay run into Tutorial (or vice versa).
            baselineGame = gameFactory.CreateNewGame(progressionMode);
            if (baselineGame is not IGameSaveSnapshotSource baselineSource)
                throw new InvalidOperationException("The new game runtime does not support save snapshot capture.");

            var baseline = await baselineSource.CaptureSaveSnapshotAsync(
                identity.Id, identity.Version, cancellationToken).ConfigureAwait(false);

            if (current.HomeServerId is not { } oldHomeId || baseline.HomeServerId is not { } newHomeId)
                throw new InvalidOperationException("Prestige requires a configured home server.");

            var installed = current.InstalledAugmentations.ToBuilder();
            foreach (var augmentationId in current.QueuedAugmentations)
                installed[augmentationId] = checked(installed.GetValueOrDefault(augmentationId) + 1);

            var favor = ConvertReputationToFavor(current.FactionFavor, current.FactionReputation, favorReputationBase, favorReputationGrowth);
            var homeFiles = current.Files
                .Where(file => file.ServerId == oldHomeId)
                .Select(file => file with { ServerId = newHomeId });
            var homeDirectories = current.Directories
                .Where(directory => directory.ServerId == oldHomeId)
                .Select(directory => directory with { ServerId = newHomeId });

            var prestigeSnapshot = baseline with
            {
                PurchasedProgramIds = current.PurchasedProgramIds,
                Files = baseline.Files.Where(file => file.ServerId != newHomeId)
                    .Concat(homeFiles).ToImmutableArray(),
                Directories = baseline.Directories.Where(directory => directory.ServerId != newHomeId)
                    .Concat(homeDirectories).ToImmutableArray(),
                FactionInvited = [],
                FactionJoined = [],
                FactionReputation = ImmutableDictionary<string, double>.Empty,
                FactionFavor = favor,
                InstalledAugmentations = installed.ToImmutable(),
                QueuedAugmentations = [],
                AugmentationInstallCount = checked(current.AugmentationInstallCount + 1),
                CompletedDialogueEntryIds = current.CompletedDialogueEntryIds,
                CommittedDialogueChoices = current.CommittedDialogueChoices,
                PendingDialogueSceneIds = [],
                PendingNarrativeDeliveries = current.PendingNarrativeDeliveries
                    .Where(delivery => delivery.Scope == NarrativeDeliveryScope.Permanent)
                    .ToImmutableArray(),
                AcknowledgedNarrativeDeliveryIds = current.AcknowledgedNarrativeDeliveryIds
                    .Where(id => id.StartsWith("permanent:", StringComparison.Ordinal))
                    .ToImmutableArray()
            };

            await baselineGame.DisposeAsync().ConfigureAwait(false);
            baselineGame = null;

            var restored = restorer.Restore(prestigeSnapshot, identity.Id, identity.Version);
            replacement = gameFactory.CreateRestoredGame(restored);

            // Persist the replacement state before swapping runtimes. A failed write leaves
            // the current session active and its previous autosave untouched.
            await saveStore.SaveAsync(
                GameSaveSlotNames.Autosave, prestigeSnapshot, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            await session.ReplaceAsync(replacement).ConfigureAwait(false);
            replacement = null;
        }
        finally
        {
            if (baselineGame is not null)
                await baselineGame.DisposeAsync().ConfigureAwait(false);
            if (replacement is not null && !ReferenceEquals(session.Current, replacement))
                await replacement.DisposeAsync().ConfigureAwait(false);

            operationLock.Release();
        }
    }

    private static ImmutableDictionary<string, double> ConvertReputationToFavor(
        IReadOnlyDictionary<string, double> existingFavor,
        IReadOnlyDictionary<string, double> reputation,
        double favorReputationBase,
        double favorReputationGrowth)
    {
        var result = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (factionId, amount) in existingFavor)
            result[factionId] = amount;

        foreach (var factionId in existingFavor.Keys.Concat(reputation.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var favor = existingFavor.GetValueOrDefault(factionId);
            var remainingReputation = reputation.GetValueOrDefault(factionId);
            while (remainingReputation >= favorReputationBase * Math.Pow(favorReputationGrowth, favor))
            {
                remainingReputation -= favorReputationBase * Math.Pow(favorReputationGrowth, favor);
                favor += 1.0;
            }

            if (favor > 0)
                result[factionId] = favor;
        }

        return result.ToImmutable();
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

            // The replacement is committed. Scripts that were running are started anew; a
            // problem with them must never turn a successful load into a failed one.
            RestartScriptProcesses(snapshot);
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

    private GameSaveSnapshot WithScriptProcesses(GameSaveSnapshot snapshot)
    {
        if (scriptProcesses is null)
            return snapshot;

        var records = scriptProcesses.CaptureProcesses()
            .Select(process => new GameSaveScriptProcessSnapshot(
                process.HostServerId,
                process.Filename,
                process.Args.ToImmutableArray(),
                process.Threads)
            {
                StorageId = process.StorageId,
                Storage = process.Storage ?? ImmutableDictionary<string, PersistedScriptValue>.Empty
            })
            .ToImmutableArray();
        return snapshot with { ScriptProcesses = records };
    }

    private void RestartScriptProcesses(GameSaveSnapshot snapshot)
    {
        if (scriptProcesses is null || snapshot.ScriptProcesses.IsDefaultOrEmpty)
            return;

        try
        {
            scriptProcesses.BeginRestart(snapshot.ScriptProcesses
                .Select(process => new PersistedScriptProcess(
                    process.HostServerId,
                    process.Filename,
                    process.Args.IsDefault ? Array.Empty<string>() : process.Args.ToArray(),
                    process.Threads)
                {
                    StorageId = process.StorageId,
                    Storage = process.Storage ?? ImmutableDictionary<string, PersistedScriptValue>.Empty
                })
                .ToArray());
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not restart the saved script processes: {0}", exception);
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
            snapshot = WithScriptProcesses(snapshot);

            await saveStore.SaveAsync(slotName, snapshot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationLock.Release();
        }
    }
}
