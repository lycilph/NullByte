using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;
using NullByte.Domain.Simulation;
using System.Collections.Immutable;
using System.Threading.Channels;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Runs commands and read-only queries against one authoritative GameState on a dedicated owner thread.
/// The caller transfers ownership of the initial state to this instance and must not
/// access or mutate it after construction.
/// </summary>
public sealed class Game : IGame, IGameQueries, IGameSaveSnapshotSource
{
    // Polling while paused keeps clock controls responsive without coupling
    // the Domain clock to threading primitives.
    private static readonly TimeSpan maximumIdleWait = TimeSpan.FromMilliseconds(50);

    private readonly GameState state;
    private readonly CommandHandlerRegistry handlers;
    private readonly GameQueryHandlerRegistry queryHandlers;
    private readonly IActorPolicy actorPolicy;
    private readonly GameRuntimeOptions options;
    private readonly IGameSimulation simulation;
    private readonly IFactsProcessor? factsProcessor;
    private readonly GameClock clock;
    private readonly GameLoopHealthMonitor? health;
    private readonly SkillFormulas skillFormulas;
    private readonly BotnetFormulas botnetFormulas;
    private readonly ActivityCatalog activityCatalog;
    private readonly ActivityFormulas activityFormulas;
    private readonly ActivityConfigurationWatcher activityWatcher;
    private readonly NarrativeCatalog narrativeCatalog;
    private readonly GameplayProgressionCatalog progressionCatalog;
    private readonly CapabilityAvailability capabilityAvailability;
    private readonly NarrativeDeliveryQueue narrativeDeliveryQueue;
    private readonly Channel<QueuedWorkItem> mailbox;
    private readonly IPersistentRandomSource? persistentRandom;
    private readonly OperationRegistry operations = new();
    private readonly PendingCommandTracker pendingCommands = new();
    private readonly GamePublisher publisher;
    private readonly object fileChangesGate = new();
    private readonly List<(Guid ServerId, string Path, string Kind, bool IsDirectory)> pendingFileChanges = [];
    private (string? Hostname, bool HasRootAccess) lastPublishedLocation;
    private string lastPublishedWorkingDirectory = string.Empty;
    private readonly TaskCompletionSource executionCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Exception? executionFailure;
    private Task<bool>? waitToRead;
    private int disposeStarted;

    public Game(
        GameState initialState,
        CommandHandlerRegistry handlers,
        IActorPolicy actorPolicy,
        GameRuntimeOptions? options = null,
        IGameSimulation? simulation = null,
        IFactsProcessor? factsProcessor = null,
        GameClockRestoreState? clockRestoreState = null,
        SkillFormulas? skillFormulas = null,
        IPersistentRandomSource? persistentRandom = null,
        BotnetFormulas? botnetFormulas = null,
        GameQueryHandlerRegistry? queryHandlers = null,
        ActivityCatalog? activityCatalog = null,
        ActivityFormulas? activityFormulas = null,
        NarrativeCatalog? narrativeCatalog = null,
        GameplayProgressionCatalog? progressionCatalog = null,
        CapabilityAvailability? capabilityAvailability = null,
        NarrativeDeliveryQueue? narrativeDeliveryQueue = null)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(actorPolicy);

        this.state = initialState;
        this.handlers = handlers;
        this.queryHandlers = queryHandlers ?? new GameQueryHandlerRegistry();
        this.actorPolicy = actorPolicy;
        this.options = options ?? new GameRuntimeOptions();
        this.factsProcessor = factsProcessor;
        this.skillFormulas = skillFormulas ?? new SkillFormulas(new BalanceConfig());
        this.botnetFormulas = botnetFormulas ?? new BotnetFormulas(new BalanceConfig());
        this.activityCatalog = activityCatalog ?? throw new ArgumentNullException(nameof(activityCatalog));
        this.activityFormulas = activityFormulas ?? new ActivityFormulas(new BalanceConfig(), this.skillFormulas);
        this.narrativeCatalog = narrativeCatalog ?? NarrativeCatalog.Empty;
        this.progressionCatalog = progressionCatalog ?? GameplayProgressionCatalog.Empty;
        this.capabilityAvailability = capabilityAvailability ??
            new CapabilityAvailability(new ProgramCatalog([], this.progressionCatalog));
        this.narrativeDeliveryQueue = narrativeDeliveryQueue ?? new NarrativeDeliveryQueue(initialState.Progression.RunId);
        activityWatcher = new ActivityConfigurationWatcher(this.activityCatalog, this.skillFormulas);
        activityWatcher.Observe(initialState);
        this.simulation = simulation ?? new GameSimulation(this.botnetFormulas, new BalanceConfig(), () => 0.5, this.activityCatalog);
        this.persistentRandom = persistentRandom;
        clock = new GameClock(this.options.TimeProvider, clockRestoreState, this.options.MaximumAccumulatedTime);
        if (this.options.Logger is { } logger)
        {
            health = new GameLoopHealthMonitor(
                logger,
                clock,
                this.options.TimeProvider,
                this.options.FixedStepDuration,
                this.options.HealthReportInterval,
                this.options.MailboxCapacity);
        }
        this.handlers.Seal();
        this.queryHandlers.Seal();

        initialState.FileSystem.Changed += OnFileSystemChanged;

        var initialView = CreateDynamicView();
        publisher = new GamePublisher(initialView);
        lastPublishedLocation = GetPlayerLocation(initialState);
        lastPublishedWorkingDirectory = initialState.Player.CurrentDirectory;
        mailbox = Channel.CreateBounded<QueuedWorkItem>(
            new BoundedChannelOptions(this.options.MailboxCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

        var executionThread = new Thread(Run)
        {
            IsBackground = true,
            Name = "NullByte Game"
        };
        executionThread.Start();
    }

    public GameDynamicView Current => publisher.Current;

    /// <summary>Validated immutable narrative content for this game session.</summary>
    public NarrativeCatalog NarrativeCatalog => narrativeCatalog;

    /// <summary>Validated immutable progression definitions available to the runtime.</summary>
    public GameplayProgressionCatalog ProgressionCatalog => progressionCatalog;

    public IObservable<GameDynamicView> Views => publisher.DynamicViews;

    public IObservable<GameEvent> Events => publisher.Events;

    public GameClock Clock => clock;

    /// <summary>
    /// Requests a durable snapshot. The authoritative state and clock are projected on the
    /// game-owner thread at the publication boundary that completes this request.
    /// </summary>
    public async Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(
        string contentId,
        string contentVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentVersion);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfNotAccepting();

        var request = new QueuedSaveSnapshot(contentId, contentVersion, cancellationToken);
        try
        {
            await mailbox.Writer.WriteAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            ThrowIfNotAccepting();
            throw new ObjectDisposedException(nameof(Game));
        }

        return await request.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<TResult> QueryAsync<TResult>(
        IGameQuery<TResult> query,
        CancellationToken cancellationToken = default) =>
        QueryCoreAsync(query, cancellationToken);

    private async Task<TResult> QueryCoreAsync<TResult>(
        IGameQuery<TResult> query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfNotAccepting();

        var queuedQuery = new QueuedQuery<TResult>(query, cancellationToken);
        try
        {
            await mailbox.Writer.WriteAsync(queuedQuery, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            ThrowIfNotAccepting();
            throw new ObjectDisposedException(nameof(Game));
        }

        // Cancellation after acceptance cancels the caller's wait. If the query has not
        // started, the owner thread also observes the token and skips its handler.
        return await queuedQuery.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommandResult<TResult>> SubmitAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfNotAccepting();

        var queuedCommand = new QueuedCommand<TResult>(command, actor);

        try
        {
            await mailbox.Writer.WriteAsync(queuedCommand, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            ThrowIfNotAccepting();
            throw new ObjectDisposedException(nameof(Game));
        }

        // Cancellation after mailbox acceptance does not abandon an accepted state transition.
        return await queuedCommand.Completion.Task.ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposeStarted, 1) == 0)
            mailbox.Writer.TryComplete();

        try
        {
            await executionCompletion.Task.ConfigureAwait(false);
        }
        finally
        {
            await publisher.WhenDeliveredAsync().ConfigureAwait(false);
        }
    }

    private void ThrowIfNotAccepting()
    {
        var failure = Volatile.Read(ref executionFailure);
        if (failure is not null)
            throw CreateRuntimeFailureException(failure);

        if (Volatile.Read(ref disposeStarted) != 0)
            throw new ObjectDisposedException(nameof(Game));
    }

    // ---- Owner thread ------------------------------------------------------------------

    private void Run()
    {
        var batch = new List<QueuedWorkItem>(options.MaximumCommandsPerBatch);

        try
        {
            do
            {
                var iterationStart = health?.BeginIteration(mailbox.Reader.Count) ?? 0;
                DrainMailbox(batch);
                var commandOutput = ExecuteCommands(batch);
                pendingCommands.CollectResolved();

                var completedSteps = RunSimulationSteps(batch, commandOutput);

                // Mailbox work remains responsive while the clock is paused or has only
                // a fractional step accumulated. Its result is completed at publication.
                if (completedSteps == 0 && (batch.Count > 0 || pendingCommands.HasResolved))
                    PublishTick(commandOutput, batch, consumesStep: false);

                // A step still due here means the per-iteration step cap was reached.
                health?.EndIteration(iterationStart, clock.HasAvailableStep(options.FixedStepDuration));
            }
            while (WaitForWork());

            CompleteShutdown();
        }
        catch (Exception exception)
        {
            // Make the failure visible before closing the writer so concurrent submissions
            // cannot be accepted after the owner thread has stopped.
            Volatile.Write(ref executionFailure, exception);
            mailbox.Writer.TryComplete(exception);

            FailOutstandingWork(exception, batch);

            executionCompletion.TrySetException(exception);
        }
        finally
        {
            // A faulted runtime ends both streams with an error so observers can tell a crash
            // from an orderly shutdown; the same exception is what SubmitAsync now throws.
            var failure = Volatile.Read(ref executionFailure);
            publisher.Complete(failure is null ? null : CreateRuntimeFailureException(failure));
        }
    }

    private void DrainMailbox(List<QueuedWorkItem> batch)
    {
        batch.Clear();
        while (batch.Count < options.MaximumCommandsPerBatch &&
               mailbox.Reader.TryRead(out var queuedCommand))
        {
            batch.Add(queuedCommand);
        }
    }

    /// <summary>
    /// Runs the batch in FIFO order. Queries execute read-only; successful commands stage output.
    /// </summary>
    private TickBuffer ExecuteCommands(IReadOnlyList<QueuedWorkItem> batch)
    {
        var output = new TickBuffer();

        foreach (var workItem in batch)
        {
            if (workItem is QueuedQuery queuedQuery)
            {
                queuedQuery.Execute(queryHandlers, state);
                if (queuedQuery.Failure is { } queryFailure)
                    ReportRecoverableException(queryFailure);
                continue;
            }

            if (workItem is QueuedSaveSnapshot)
                continue;

            if (workItem is not QueuedCommand queuedCommand)
                throw new InvalidOperationException($"Unknown game work item '{workItem.GetType().Name}'.");

            try
            {
                var context = new CommandContext(queuedCommand.Actor, GamePublisher.StageEvent, operations);
                var outcome = queuedCommand.Execute(handlers, actorPolicy, state, context);

                if (outcome == CommandOutcome.Succeeded)
                {
                    output.Events.AddRange(context.PendingEvents);
                    foreach (var fact in context.PendingFacts)
                        output.AddFact(fact);
                }

                if (outcome != CommandOutcome.Discarded)
                {
                    // Cancellations are staged like events: a rejected or failed command cancels nothing.
                    context.ApplyCancellations();
                    operations.AddRange(context.PendingOperations);
                }

                pendingCommands.Track(queuedCommand);
            }
            catch (Exception exception)
            {
                ReportRecoverableException(exception);
                queuedCommand.SetUnexpectedFailure();
            }
        }

        return output;
    }

    /// <summary>
    /// Runs as many fixed steps as the clock allows. The work items of this iteration and their
    /// output are published with the first step; later steps start from an empty buffer.
    /// </summary>
    private int RunSimulationSteps(IReadOnlyList<QueuedWorkItem> batch, TickBuffer commandOutput)
    {
        var stepDuration = options.FixedStepDuration;
        clock.AccumulateElapsedTime();

        var tick = commandOutput;
        var workItemsToComplete = batch;
        var completedSteps = 0;

        while (completedSteps < options.MaximumSimulationStepsPerIteration &&
               clock.HasAvailableStep(stepDuration))
        {
            var stepStart = health?.BeginStep() ?? 0;
            AdvanceSimulation(tick, stepDuration);
            PublishTick(tick, workItemsToComplete, consumesStep: true);
            health?.EndStep(stepStart);

            completedSteps++;
            tick = new TickBuffer();
            workItemsToComplete = [];
        }

        return completedSteps;
    }

    private void AdvanceSimulation(TickBuffer tick, TimeSpan stepDuration)
    {
        // The clock consumes this duration only after the domain step succeeds.
        var simulationFacts = simulation.Advance(state, stepDuration);
        ArgumentNullException.ThrowIfNull(simulationFacts);

        var operationContext = new OperationContext(GamePublisher.StageEvent);
        try
        {
            operations.Advance(state, stepDuration, operationContext);
        }
        finally
        {
            operationContext.Complete();
        }

        // Operation callbacks run inside the registry's iteration, so their failures are
        // reported afterwards. The commands that own those operations already see the outcome.
        foreach (var failure in operationContext.Failures)
            ReportRecoverableException(failure);

        pendingCommands.CollectResolved();

        // Facts are validated here, outside the operation callbacks, so an invalid fact
        // faults the runtime instead of failing only the command that owns the operation.
        tick.Events.AddRange(operationContext.PendingEvents);
        foreach (var fact in operationContext.PendingFacts)
            tick.AddFact(fact);
        foreach (var fact in simulationFacts)
            tick.AddFact(fact);
    }

    /// <summary>
    /// Processes consequences, publishes the snapshot and events, and only then completes the
    /// callers whose mailbox work is covered by this publication.
    /// </summary>
    private void PublishTick(TickBuffer tick, IReadOnlyList<QueuedWorkItem> commandsToComplete, bool consumesStep)
    {
        PublishFileChanges(tick.Events, tick.AddFact);
        ProcessFacts(tick);
        PublishFileChanges(tick.Events);
        PublishLocationChanges(tick.Events);

        // Observed after every state change of this tick (commands, operations, simulation, facts) so one
        // event per publication tells activity pages to reload their configuration.
        if (activityWatcher.Observe(state))
            tick.Events.Add(GamePublisher.StageEvent(sequence => new ActivityConfigurationChangedEvent(sequence)));

        // Build the immutable view before consuming time so projection failures
        // cannot advance the clock without publishing a corresponding snapshot.
        var snapshot = CreateDynamicView();
        if (consumesStep)
            clock.CompleteStep(options.FixedStepDuration);

        foreach (var saveRequest in commandsToComplete.OfType<QueuedSaveSnapshot>())
        {
            saveRequest.Capture(() =>
                GameSaveSnapshotFactory.Create(state, clock.CaptureRestoreState(), persistentRandom?.State, narrativeDeliveryQueue.Capture()));
            if (saveRequest.Failure is { } captureFailure)
                ReportRecoverableException(captureFailure);
        }

        publisher.Publish(snapshot, tick.Events);

        foreach (var workItem in commandsToComplete)
            workItem.CompleteAfterPublication();
        pendingCommands.CompleteResolved();
    }

    /// <summary>
    /// Blocks until mailbox work arrives or the next step is due. Returns false once the mailbox is closed.
    /// </summary>
    private bool WaitForWork()
    {
        if (mailbox.Reader.Completion.IsCompleted)
            return false;

        waitToRead ??= mailbox.Reader.WaitToReadAsync().AsTask();
        var waitDuration = clock.GetWaitDuration(options.FixedStepDuration);
        if (waitDuration == Timeout.InfiniteTimeSpan || waitDuration > maximumIdleWait)
            waitDuration = maximumIdleWait;

        using var delayCancellation = new CancellationTokenSource();
        var delay = Task.Delay(waitDuration, options.TimeProvider, delayCancellation.Token);
        Task.WhenAny(waitToRead, delay).GetAwaiter().GetResult();
        delayCancellation.Cancel();

        if (!waitToRead.IsCompleted)
            return true;

        if (!waitToRead.GetAwaiter().GetResult())
            return false;

        waitToRead = null;
        return true;
    }

    // The Domain VFS raises Changed synchronously on the mutating (owner) thread.
    // Record and publish at the tick boundary so file events join the ordered stream.
    private void OnFileSystemChanged(NullByte.Domain.Files.FileChange change)
    {
        lock (fileChangesGate)
        {
            pendingFileChanges.Add((
                change.ServerId.Value,
                change.Path,
                change.Kind.ToString().ToLowerInvariant(),
                change.IsDirectory));
        }
    }

    private void PublishFileChanges(ICollection<GameEvent> events, Action<IGameFact>? publishFact = null)
    {
        List<(Guid ServerId, string Path, string Kind, bool IsDirectory)> changes;
        lock (fileChangesGate)
        {
            if (pendingFileChanges.Count == 0)
                return;
            changes = [.. pendingFileChanges];
            pendingFileChanges.Clear();
        }

        // File creation is a gameplay fact; unlike the presentation event stream it is not
        // coalesced, so a create followed by a write in the same tick still counts once.
        if (publishFact is not null)
        {
            foreach (var change in changes.Where(change =>
                         !change.IsDirectory && change.Kind.Equals("created", StringComparison.Ordinal)))
            {
                string hostname;
                try
                {
                    hostname = state.Network.GetServer(new NullByte.Domain.Networking.ServerId(change.ServerId)).Hostname;
                }
                catch (KeyNotFoundException)
                {
                    continue;
                }

                publishFact(new FileCreatedFact(
                    change.ServerId,
                    hostname,
                    change.Path,
                    Path.GetFileName(change.Path)));
            }
        }

        // Coalesce repeated changes to one path within this publication: last kind wins,
        // first-occurrence order is preserved.
        var order = new List<(Guid ServerId, string Path, string Kind, bool IsDirectory)>();
        var indexByKey = new Dictionary<(Guid, string, bool), int>();
        foreach (var change in changes)
        {
            var key = (change.ServerId, change.Path, change.IsDirectory);
            if (indexByKey.TryGetValue(key, out var index))
                order[index] = change;
            else
            {
                indexByKey[key] = order.Count;
                order.Add(change);
            }
        }

        foreach (var change in order)
        {
            string hostname;
            try
            {
                hostname = state.Network.GetServer(new NullByte.Domain.Networking.ServerId(change.ServerId)).Hostname;
            }
            catch (KeyNotFoundException)
            {
                continue;
            }

            events.Add(GamePublisher.StageEvent(sequence =>
                new FileChangedEvent(sequence, change.ServerId, hostname, change.Path, change.Kind, change.IsDirectory)));
        }
    }

    private void PublishLocationChanges(ICollection<GameEvent> events)
    {
        var location = GetPlayerLocation(state);
        if (location != lastPublishedLocation)
        {
            events.Add(GamePublisher.StageEvent(sequence =>
                new PlayerLocationChangedEvent(sequence, location.Hostname, location.HasRootAccess)));
            lastPublishedLocation = location;
        }

        var workingDirectory = state.Player.CurrentDirectory;
        if (!string.Equals(workingDirectory, lastPublishedWorkingDirectory, StringComparison.Ordinal))
        {
            events.Add(GamePublisher.StageEvent(sequence =>
                new WorkingDirectoryChangedEvent(sequence, workingDirectory)));
            lastPublishedWorkingDirectory = workingDirectory;
        }
    }

    private GameDynamicView CreateDynamicView() =>
        GameDynamicViewFactory.Create(state, operations.Active, skillFormulas, activityCatalog, activityFormulas) with
        {
            AvailableCapabilityIds = capabilityAvailability.GetAvailableCapabilityIds(state),
            PendingNarrativeDeliveries = narrativeDeliveryQueue.Pending,
            PendingDialogueSceneIds = state.DialogueHistory.PendingSceneIds,
            PendingDialogueSceneNotices = narrativeCatalog.DialogueEntries
                .Where(entry => entry.Kind == DialogueEntryKind.Scene &&
                    state.DialogueHistory.IsScenePending(entry.Id) &&
                    !string.IsNullOrWhiteSpace(entry.PendingNotice))
                .Select(entry => new DialogueSceneNotice(entry.Id, entry.PendingNotice!))
                .ToImmutableArray()
        };

    private static (string? Hostname, bool HasRootAccess) GetPlayerLocation(GameState gameState)
    {
        if (gameState.Player.CurrentServerId is not { } currentServerId)
            return (null, false);

        var server = gameState.Network.GetServer(currentServerId);
        return (server.Hostname, server.HasRootAccess);
    }

    private void ProcessFacts(TickBuffer tick)
    {
        if (factsProcessor is null)
            return;

        var context = new GameTickContext(GamePublisher.StageEvent);
        try
        {
            factsProcessor.Process(state, tick.Facts.ToImmutableArray(), context);
            tick.Events.AddRange(context.PendingEvents);
        }
        catch (Exception exception)
        {
            // Authored progression or narrative content must not be able to end the session.
            // Output staged by the failed pass is dropped; state it already changed is not
            // rolled back (see ARCHITECTURE.md), so processors should validate before mutating.
            ReportRecoverableException(exception);
        }
        finally
        {
            context.Complete();
        }
    }

    // ---- Shutdown and failure ----------------------------------------------------------

    private void CompleteShutdown()
    {
        state.FileSystem.Changed -= OnFileSystemChanged;

        // Commands still waiting receive a normal shutdown rejection. Queries still queued
        // after the owner loop ends are faulted with ObjectDisposedException.
        while (mailbox.Reader.TryRead(out var workItem))
            workItem.SetShutdown();

        pendingCommands.RejectAsShutdown();
        operations.Clear();
        executionCompletion.TrySetResult();
    }

    /// <summary>
    /// Fails every work item that has not produced a result yet, plus commands waiting on operations.
    /// </summary>
    private void FailOutstandingWork(Exception exception, IReadOnlyList<QueuedWorkItem> currentBatch)
    {
        state.FileSystem.Changed -= OnFileSystemChanged;

        while (mailbox.Reader.TryRead(out var workItem))
            workItem.SetException(exception);

        foreach (var workItem in currentBatch)
            workItem.SetException(exception);

        pendingCommands.Fail(exception);
        operations.Clear();
    }

    private void ReportRecoverableException(Exception exception)
    {
        try
        {
            options.CommandExceptionObserver?.Invoke(exception);
        }
        catch
        {
            // A diagnostics callback must never fault the game-state owner thread.
        }
    }

    private static InvalidOperationException CreateRuntimeFailureException(Exception failure) =>
        new("The game runtime has faulted and can no longer accept work.", failure);
}
