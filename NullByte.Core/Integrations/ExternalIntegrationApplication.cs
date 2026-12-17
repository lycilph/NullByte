using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Scripting;

namespace NullByte.Core.Integrations;

/// <summary>
/// Implements the external-editor use cases on top of existing game queries,
/// commands and scripting language services.
/// </summary>
public sealed class ExternalIntegrationApplication : IExternalIntegrationApplication
{
    private readonly IGameSession session;
    private readonly IScriptLanguageService languageService;
    private readonly IScriptSourceSnapshotProvider sourceSnapshotProvider;
    private readonly IScriptLauncher scriptLauncher;

    public ExternalIntegrationApplication(
        IGameSession session,
        IScriptLanguageService languageService,
        IScriptSourceSnapshotProvider sourceSnapshotProvider,
        IScriptLauncher scriptLauncher)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(languageService);
        ArgumentNullException.ThrowIfNull(sourceSnapshotProvider);
        ArgumentNullException.ThrowIfNull(scriptLauncher);

        this.session = session;
        this.languageService = languageService;
        this.sourceSnapshotProvider = sourceSnapshotProvider;
        this.scriptLauncher = scriptLauncher;
    }

    public IDisposable SubscribeToEvents(Action<GameEvent> handler, Action? onSessionChanged = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new SessionEventSubscription(session, handler, onSessionChanged);
    }

    private sealed class SessionEventSubscription : IObserver<GameEvent>, IDisposable
    {
        private readonly object sync = new();
        private readonly IGameSession session;
        private readonly Action<GameEvent> handler;
        private readonly Action? onSessionChanged;
        private IDisposable? subscription;
        private IGame? subscribedGame;
        private bool disposed;

        public SessionEventSubscription(IGameSession session, Action<GameEvent> handler, Action? onSessionChanged)
        {
            this.session = session;
            this.handler = handler;
            this.onSessionChanged = onSessionChanged;
            session.Changed += OnSessionChanged;
            Subscribe(session.Current);
        }

        public void OnNext(GameEvent value)
        {
            lock (sync)
            {
                if (disposed) return;
                handler(value);
            }
        }

        public void OnError(Exception error) =>
            System.Diagnostics.Trace.TraceError("External integration game-event stream failed: {0}", error);

        public void OnCompleted() { }

        private void OnSessionChanged(IGame game)
        {
            lock (sync)
            {
                if (disposed) return;
                Subscribe(game);
                onSessionChanged?.Invoke();
            }
        }

        private void Subscribe(IGame game)
        {
            if (ReferenceEquals(subscribedGame, game)) return;
            subscription?.Dispose();
            subscribedGame = game;
            subscription = game.Events.Subscribe(this);
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                session.Changed -= OnSessionChanged;
                subscription?.Dispose();
                subscription = null;
                subscribedGame = null;
            }
        }
    }

    public async Task<ExternalIntegrationServerList> ListServersAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        var overview = await session.Queries.QueryAsync(
            new GetNetworkOverviewQuery(), cancellationToken).ConfigureAwait(false);
        return new ExternalIntegrationServerList(
            overview.DiscoveredServers
                .Select(server => new ExternalIntegrationServer(server.Id, server.Hostname, server.IsCurrent))
                .ToArray());
    }

    public async Task<ExternalIntegrationWorkspace?> GetWorkspaceAsync(
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (profile.CurrentServerId is not { } serverId)
            return null;

        var server = await session.Queries.QueryAsync(new GetServerDetailsQuery(serverId), cancellationToken)
            .ConfigureAwait(false);
        return server is null
            ? null
            : new ExternalIntegrationWorkspace(
                server.Id,
                server.Hostname,
                profile.CurrentDirectory,
                server.RamGb,
                server.HasRootAccess);
    }

    public Task<CommandResult<DirectoryListingView>> ListDirectoryAsync(
        Actor actor,
        Guid serverId,
        string directory,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        ArgumentNullException.ThrowIfNull(directory);
        return session.Current.SubmitAsync(
            new EditorDirectoryCommand(serverId, directory),
            actor,
            cancellationToken);
    }

    public Task<CommandResult<EditorFileResult>> ReadFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return session.Current.SubmitAsync(
            new EditorFileCommand(
                EditorFileOperation.Read,
                path,
                ExpectedServerId: serverId.ToString(),
                TargetServerId: serverId),
            actor,
            cancellationToken);
    }

    public Task<CommandResult<EditorFileResult>> WriteFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        string content,
        DateTimeOffset? expectedModifiedAt,
        bool mustNotExist,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);
        if (serverId == Guid.Empty)
            throw new ArgumentException("A valid server ID is required.", nameof(serverId));
        if (mustNotExist && expectedModifiedAt is not null)
            throw new ArgumentException("A create-only write cannot include an expected modification timestamp.");
        if (!mustNotExist && expectedModifiedAt is null)
            throw new ArgumentException("An expected modification timestamp is required when overwriting a file.");

        return session.Current.SubmitAsync(
            new EditorFileCommand(
                EditorFileOperation.Write,
                path,
                content,
                ExpectedServerId: serverId.ToString(),
                ExpectedModifiedAt: expectedModifiedAt,
                TargetServerId: serverId,
                MustNotExist: mustNotExist),
            actor,
            cancellationToken);
    }

    public Task<CommandResult<EditorFileSystemResult>> ManageFileSystemAsync(
        Actor actor,
        Guid serverId,
        EditorFileSystemOperation operation,
        string path,
        string? destinationPath = null,
        bool recursive = false,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (serverId == Guid.Empty)
            throw new ArgumentException("A valid server ID is required.", nameof(serverId));
        if (!Enum.IsDefined(operation))
            throw new ArgumentOutOfRangeException(nameof(operation));
        if (operation == EditorFileSystemOperation.Move && string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("A destination path is required for a move.", nameof(destinationPath));
        if (operation != EditorFileSystemOperation.Move && destinationPath is not null)
            throw new ArgumentException("A destination path is only valid for a move.", nameof(destinationPath));
        if (operation != EditorFileSystemOperation.Delete && recursive)
            throw new ArgumentException("Recursive mode is only valid for deletion.", nameof(recursive));

        return session.Current.SubmitAsync(
            new EditorFileSystemCommand(operation, serverId, path, destinationPath, recursive),
            actor,
            cancellationToken);
    }

    public async Task<ScriptCompletionResult> GetCompletionsAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        ScriptCompletionTriggerKind triggerKind,
        char? triggerCharacter,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, caretOffset, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        request = request with { TriggerKind = triggerKind, TriggerCharacter = triggerCharacter };
        return await languageService.GetCompletionsAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptHoverResult?> GetHoverAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, caretOffset, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return await languageService.GetHoverAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, caretOffset, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return await languageService.GetSignatureHelpAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptDefinitionResult?> GetDefinitionAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, caretOffset, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return await languageService.GetDefinitionAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, 0, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return await languageService.GetDiagnosticsAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptStartResult> RunScriptAsync(
        Actor actor,
        Guid serverId,
        string fileName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default)
    {
        EnsureIntegrationActor(actor);
        if (serverId == Guid.Empty)
            throw new ArgumentException("A valid server ID is required.", nameof(serverId));
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Any(argument => argument is null))
            throw new ArgumentException("Script arguments cannot contain null values.", nameof(arguments));

        var servers = await ListServersAsync(actor, cancellationToken).ConfigureAwait(false);
        var server = servers.Servers.SingleOrDefault(item => item.ServerId == serverId);
        if (server is null)
            return ScriptStartResult.Failure("The target server is not discovered.");

        // Submit a policy-checked request under the Integration actor before handing
        // process creation to the existing game-owned script lifecycle.
        var authorization = await session.Current.SubmitAsync(
            new IntegrationScriptRunCommand(serverId, fileName),
            actor,
            cancellationToken).ConfigureAwait(false);
        if (!authorization.IsSuccess)
            return ScriptStartResult.Failure(
                authorization.Message ?? "The script execution request was rejected.");

        return await scriptLauncher.StartAsync(
            server.Hostname,
            fileName,
            arguments,
            threads: 1,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptRamCostResult> GetRamCostAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default)
    {
        EnsureLanguageRequest(actor, serverId, documentId, fileName, sourceText, openDocuments);
        var request = await CreateLanguageRequestAsync(
            serverId, documentId, fileName, sourceText, 0, documentVersion,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return await languageService.GetRamCostAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ScriptLanguageRequest> CreateLanguageRequestAsync(
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken)
    {
        var includedFiles = await sourceSnapshotProvider.GetIncludedSourcesAsync(
            serverId,
            fileName,
            sourceText,
            openDocuments,
            cancellationToken).ConfigureAwait(false);
        return new ScriptLanguageRequest(
            documentId,
            fileName,
            sourceText,
            caretOffset,
            documentVersion,
            includedFiles);
    }

    private static void EnsureLanguageRequest(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        IReadOnlyList<ScriptSourceFile> openDocuments)
    {
        EnsureIntegrationActor(actor);
        if (serverId == Guid.Empty)
            throw new ArgumentException("A valid server ID is required.", nameof(serverId));
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(openDocuments);
    }

    private static void EnsureIntegrationActor(Actor actor)
    {
        if (actor.Kind != ActorKind.Integration || string.IsNullOrWhiteSpace(actor.Id))
            throw new UnauthorizedAccessException("External integration operations require an integration actor.");
    }
}
