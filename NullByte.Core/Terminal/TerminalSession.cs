using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.Gameplay;
using NullByte.Core.Narrative;

namespace NullByte.Core.Terminal;

/// <summary>
/// Owns the terminal transcript and coordinates submitted commands.
/// Background notifications are marshaled to the captured synchronization context.
/// </summary>
public sealed class TerminalSession : ITerminalSession
{
    private readonly IRoutineDispatcher commandDispatcher;
    private readonly IGameSession? gameSession;
    private readonly SynchronizationContext? synchronizationContext = SynchronizationContext.Current;
    private readonly Lock sync = new();
    private readonly Lock promptSync = new();
    private IDisposable? gameEventSubscription;
    private IDisposable? gameViewSubscription;
    private readonly HashSet<string> presentedNarrativeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IGame> pendingNarrativeAcknowledgements = new(StringComparer.Ordinal);
    private readonly List<PendingNarrativePresentation> deferredNarrativeDeliveries = [];
    private readonly HashSet<string> presentedDialogueSceneIds = new(StringComparer.Ordinal);
    private readonly List<PendingDialogueNotice> deferredDialogueNotices = [];
    private readonly Lock narrativeSync = new();
    private bool isDispatchingCommand;
    private bool isOperationCompletionPending;
    private bool isAsyncOutputPending;
    private PromptState promptState = new(null, false, string.Empty);
    private long gameGeneration;
    private long locationRevision;
    private long directoryRevision;
    private int disposed;

    private readonly List<TerminalOutputEntry> output = CreateStartupOutput();

    private static List<TerminalOutputEntry> CreateStartupOutput() =>
    [
        new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalOutputKind.System),
        new("Terminal session initialized.", TerminalOutputKind.System),
        new(string.Empty),
        new("Type 'help' to see available commands.", TerminalOutputKind.System),
        new(string.Empty)
    ];

    public TerminalSession(IRoutineDispatcher commandDispatcher, IGameSession? gameSession = null)
    {
        ArgumentNullException.ThrowIfNull(commandDispatcher);
        this.commandDispatcher = commandDispatcher;
        this.gameSession = gameSession;
        this.commandDispatcher.OutputProduced += AppendOutput;
        this.commandDispatcher.OperationProgressChanged += OnOperationProgressChanged;
        this.commandDispatcher.AsyncOutputPendingChanged += OnAsyncOutputPendingChanged;

        if (gameSession is not null)
        {
            gameSession.Changed += OnGameSessionChanged;
            SubscribeToGame(gameSession.Current);
        }
    }

    public string Prompt
    {
        get
        {
            var state = Volatile.Read(ref promptState);
            if (state.Hostname is null)
                return "guest@nullbyte $ ";

            var user = state.HasRootAccess ? "root" : "guest";
            var directory = string.IsNullOrEmpty(state.CurrentDirectory)
                ? string.Empty
                : $":/{state.CurrentDirectory}";
            return $"{user}@{state.Hostname}{directory} $ ";
        }
    }

    public IReadOnlyList<TerminalOutputEntry> Output
    {
        get
        {
            lock (sync)
                return output.ToArray();
        }
    }

    public event Action<TerminalOutputEntry>? OutputAdded;
    public event Action? PromptChanged;
    public event Action<string>? EditorOpenRequested;
    public event Action? OutputCleared;
    public bool IsBusy => ActiveOperation is not null;
    public TerminalOperationProgress? ActiveOperation => commandDispatcher.ActiveOperation;
    public event Action? OperationStateChanged;

    public void CancelActiveOperation() => commandDispatcher.CancelActiveOperation();

    public Task<CompletionResult> CompleteAsync(
        string input,
        int cursorPosition,
        CancellationToken cancellationToken = default) =>
        commandDispatcher.CompleteAsync(input, cursorPosition, cancellationToken);

    public void SubmitCommand(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var submittedCommand = command.Trim();
        if (submittedCommand.Length == 0 || IsBusy)
            return;

        lock (narrativeSync)
            isDispatchingCommand = true;

        try
        {
            AppendOutput(new TerminalOutputEntry($"{Prompt}{submittedCommand}", TerminalOutputKind.Command));
            var result = commandDispatcher.Dispatch(submittedCommand);
            if (result.ClearOutput)
            {
                lock (sync)
                    output.Clear();

                Publish(() => OutputCleared?.Invoke());
            }

            foreach (var entry in result.Output)
                AppendOutput(entry);

            if (result.OpenEditorPath is { } path)
                Publish(() => EditorOpenRequested?.Invoke(path));
        }
        finally
        {
            lock (narrativeSync)
                isDispatchingCommand = false;

            ReleaseDeferredNarrativeIfReady();
        }
    }

    public void AppendOutput(TerminalOutputEntry entry)
    {
        if (!TryAppendOutput(entry))
            return;

        lock (narrativeSync)
        {
            if (isOperationCompletionPending)
                isOperationCompletionPending = false;
        }

        ReleaseDeferredNarrativeIfReady();
    }

    private bool TryAppendOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Volatile.Read(ref disposed) != 0)
            return false;

        lock (sync)
        {
            if (Volatile.Read(ref disposed) != 0)
                return false;
            output.Add(entry);
        }

        Publish(() => OutputAdded?.Invoke(entry));
        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        commandDispatcher.OutputProduced -= AppendOutput;
        commandDispatcher.OperationProgressChanged -= OnOperationProgressChanged;
        commandDispatcher.AsyncOutputPendingChanged -= OnAsyncOutputPendingChanged;
        if (gameSession is not null)
            gameSession.Changed -= OnGameSessionChanged;
        gameEventSubscription?.Dispose();
        gameViewSubscription?.Dispose();
    }

    private void OnGameSessionChanged(IGame replacement)
    {
        ClearOutput();
        SubscribeToGame(replacement);
    }

    private void ClearOutput()
    {
        var startupOutput = CreateStartupOutput();
        lock (sync)
        {
            output.Clear();
            output.AddRange(startupOutput);
        }

        Publish(() => OutputCleared?.Invoke());
        foreach (var entry in startupOutput)
            Publish(() => OutputAdded?.Invoke(entry));
    }

    private void SubscribeToGame(IGame game)
    {
        gameEventSubscription?.Dispose();
        gameViewSubscription?.Dispose();
        lock (narrativeSync)
        {
            presentedNarrativeIds.Clear();
            deferredNarrativeDeliveries.Clear();
            pendingNarrativeAcknowledgements.Clear();
            presentedDialogueSceneIds.Clear();
            deferredDialogueNotices.Clear();
            isOperationCompletionPending = false;
        }
        long generation;
        lock (promptSync)
        {
            generation = ++gameGeneration;
            locationRevision = 0;
            directoryRevision = 0;
            Volatile.Write(ref promptState, new PromptState(null, false, string.Empty));
        }

        gameEventSubscription = game.Events.Subscribe(new GameEventObserver(this));
        gameViewSubscription = game.Views.Subscribe(new GameViewObserver(this, game));
        OnGameViewChanged(game, game.Current);
        _ = InitializePromptAsync(game, generation);
    }

    private async Task InitializePromptAsync(IGame game, long generation)
    {
        if (game is not IGameQueries queries)
            return;

        long initialLocationRevision;
        long initialDirectoryRevision;
        lock (promptSync)
        {
            initialLocationRevision = locationRevision;
            initialDirectoryRevision = directoryRevision;
        }

        try
        {
            var profile = await queries.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
            ServerDetailsView? server = profile.CurrentServerId is { } serverId
                ? await queries.QueryAsync(new GetServerDetailsQuery(serverId)).ConfigureAwait(false)
                : null;

            lock (promptSync)
            {
                if (generation != gameGeneration ||
                    gameSession is not null && !ReferenceEquals(gameSession.Current, game))
                    return;

                var current = promptState;
                Volatile.Write(ref promptState, current with
                {
                    Hostname = locationRevision == initialLocationRevision ? server?.Hostname : current.Hostname,
                    HasRootAccess = locationRevision == initialLocationRevision
                        ? server?.HasRootAccess ?? false
                        : current.HasRootAccess,
                    CurrentDirectory = directoryRevision == initialDirectoryRevision
                        ? profile.CurrentDirectory
                        : current.CurrentDirectory
                });
            }

            Publish(() => PromptChanged?.Invoke());
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not initialize terminal prompt: {0}", exception);
        }
    }

    private void OnGameViewChanged(IGame game, GameDynamicView view)
    {
        foreach (var notice in view.PendingDialogueSceneNotices)
        {
            lock (narrativeSync)
            {
                if (!presentedDialogueSceneIds.Add(notice.SceneId))
                    continue;

                if (isDispatchingCommand || isOperationCompletionPending || isAsyncOutputPending)
                {
                    deferredDialogueNotices.Add(new PendingDialogueNotice(notice.Message));
                    continue;
                }
            }

            PresentDialogueNotice(notice.Message);
        }

        foreach (var delivery in view.PendingNarrativeDeliveries)
        {
            lock (narrativeSync)
            {
                if (!presentedNarrativeIds.Add(delivery.Id))
                    continue;

                if (isDispatchingCommand || isOperationCompletionPending || isAsyncOutputPending)
                {
                    deferredNarrativeDeliveries.Add(new PendingNarrativePresentation(game, delivery));
                    continue;
                }
            }

            PresentNarrativeDelivery(game, delivery);
        }
    }

    private void PresentNarrativeDelivery(IGame game, NarrativeDelivery delivery)
    {
        lock (narrativeSync)
            pendingNarrativeAcknowledgements[delivery.Id] = game;

        if (!TryAppendOutput(new TerminalOutputEntry(
            delivery.Message,
            TerminalOutputKind.Narrative,
            delivery.Id)))
        {
            lock (narrativeSync)
            {
                presentedNarrativeIds.Remove(delivery.Id);
                pendingNarrativeAcknowledgements.Remove(delivery.Id);
            }
        }
    }

    /// <summary>
    /// Acknowledges a delivery only after the presentation layer has projected it
    /// into its visible transcript collection.
    /// </summary>
    public async Task AcknowledgeNarrativeDeliveryAsync(string deliveryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deliveryId);
        IGame? game;
        lock (narrativeSync)
            pendingNarrativeAcknowledgements.TryGetValue(deliveryId, out game);

        if (game is null)
            return;

        try
        {
            await game.SubmitAsync(
                new AcknowledgeNarrativeDeliveryCommand(deliveryId),
                new Actor(ActorKind.System, "narrative-presentation")).ConfigureAwait(false);

            lock (narrativeSync)
                pendingNarrativeAcknowledgements.Remove(deliveryId);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            lock (narrativeSync)
                presentedNarrativeIds.Remove(deliveryId);

            System.Diagnostics.Trace.TraceError(
                "Could not acknowledge narrative delivery '{0}': {1}", deliveryId, exception);
        }
    }

    private void OnGameEvent(GameEvent gameEvent)
    {
        lock (promptSync)
        {
            var current = promptState;
            switch (gameEvent)
            {
                case PlayerLocationChangedEvent location:
                    locationRevision++;
                    Volatile.Write(ref promptState, current with
                    {
                        Hostname = location.Hostname,
                        HasRootAccess = location.HasRootAccess
                    });
                    break;
                case WorkingDirectoryChangedEvent directory:
                    directoryRevision++;
                    Volatile.Write(ref promptState, current with
                    {
                        CurrentDirectory = directory.CurrentDirectory
                    });
                    break;
                default:
                    return;
            }
        }

        Publish(() => PromptChanged?.Invoke());
    }

    private void OnOperationProgressChanged(TerminalOperationProgress? operation)
    {
        lock (narrativeSync)
        {
            if (operation is null && commandDispatcher.ActiveOperation is null)
                isOperationCompletionPending = true;
        }

        ReleaseDeferredNarrativeIfReady();
        Publish(() => OperationStateChanged?.Invoke());
    }

    private void OnAsyncOutputPendingChanged(bool isPending)
    {
        lock (narrativeSync)
            isAsyncOutputPending = isPending;

        if (!isPending)
            ReleaseDeferredNarrativeIfReady();
    }

    private void ReleaseDeferredNarrativeIfReady()
    {
        PendingNarrativePresentation[] deferredDeliveries;
        PendingDialogueNotice[] deferredNotices;
        lock (narrativeSync)
        {
            if (isDispatchingCommand || isOperationCompletionPending || isAsyncOutputPending ||
                deferredNarrativeDeliveries.Count == 0 && deferredDialogueNotices.Count == 0)
                return;

            deferredDeliveries = [.. deferredNarrativeDeliveries];
            deferredNarrativeDeliveries.Clear();
            deferredNotices = [.. deferredDialogueNotices];
            deferredDialogueNotices.Clear();
        }

        foreach (var presentation in deferredDeliveries)
            PresentNarrativeDelivery(presentation.Game, presentation.Delivery);

        foreach (var notice in deferredNotices)
            PresentDialogueNotice(notice.Message);
    }

    private void PresentDialogueNotice(string message) =>
        TryAppendOutput(new TerminalOutputEntry(message, TerminalOutputKind.Narrative));

    private void Publish(Action notification)
    {
        if (synchronizationContext is not null &&
            SynchronizationContext.Current != synchronizationContext)
        {
            synchronizationContext.Post(_ => notification(), null);
            return;
        }

        notification();
    }

    private sealed record PromptState(string? Hostname, bool HasRootAccess, string CurrentDirectory);

    private sealed record PendingNarrativePresentation(IGame Game, NarrativeDelivery Delivery);

    private sealed record PendingDialogueNotice(string Message);

    private sealed class GameEventObserver(TerminalSession session) : IObserver<GameEvent>
    {
        public void OnNext(GameEvent value) => session.OnGameEvent(value);
        public void OnError(Exception error) =>
            System.Diagnostics.Trace.TraceError("Terminal game-event stream failed: {0}", error);
        public void OnCompleted() { }
    }

    private sealed class GameViewObserver(TerminalSession session, IGame game) : IObserver<GameDynamicView>
    {
        public void OnNext(GameDynamicView value) => session.OnGameViewChanged(game, value);
        public void OnError(Exception error) =>
            System.Diagnostics.Trace.TraceError("Terminal game-view stream failed: {0}", error);
        public void OnCompleted() { }
    }
}
