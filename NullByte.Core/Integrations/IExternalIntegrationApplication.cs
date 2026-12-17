using NullByte.Core.Files;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;

namespace NullByte.Core.Integrations;

/// <summary>
/// Application-facing operations available to authenticated external integrations.
/// All reads use typed game queries; writes use game commands submitted under the
/// integration actor. No transport or presentation types cross this boundary.
/// </summary>
public interface IExternalIntegrationApplication
{
    /// <summary>Subscribes to events from the active game, following game-session replacement.</summary>
    IDisposable SubscribeToEvents(Action<GameEvent> handler, Action? onSessionChanged = null);

    Task<ExternalIntegrationServerList> ListServersAsync(
        Actor actor,
        CancellationToken cancellationToken = default);

    Task<ExternalIntegrationWorkspace?> GetWorkspaceAsync(
        Actor actor,
        CancellationToken cancellationToken = default);

    Task<CommandResult<DirectoryListingView>> ListDirectoryAsync(
        Actor actor,
        Guid serverId,
        string directory,
        CancellationToken cancellationToken = default);

    Task<CommandResult<EditorFileResult>> ReadFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        CancellationToken cancellationToken = default);

    Task<CommandResult<EditorFileResult>> WriteFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        string content,
        DateTimeOffset? expectedModifiedAt,
        bool mustNotExist,
        CancellationToken cancellationToken = default);

    Task<CommandResult<EditorFileSystemResult>> ManageFileSystemAsync(
        Actor actor,
        Guid serverId,
        EditorFileSystemOperation operation,
        string path,
        string? destinationPath = null,
        bool recursive = false,
        CancellationToken cancellationToken = default);

    Task<ScriptCompletionResult> GetCompletionsAsync(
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
        CancellationToken cancellationToken = default);

    Task<ScriptHoverResult?> GetHoverAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);

    Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);

    Task<ScriptDefinitionResult?> GetDefinitionAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        int caretOffset,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);

    Task<ScriptStartResult> RunScriptAsync(
        Actor actor,
        Guid serverId,
        string fileName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default);

    Task<ScriptRamCostResult> GetRamCostAsync(
        Actor actor,
        Guid serverId,
        string documentId,
        string fileName,
        string sourceText,
        long documentVersion,
        IReadOnlyList<ScriptSourceFile> openDocuments,
        CancellationToken cancellationToken = default);
}

/// <summary>Current player workspace details exposed to an external editor.</summary>
public sealed record ExternalIntegrationWorkspace(
    Guid ServerId,
    string Hostname,
    string CurrentDirectory,
    double RamGb,
    bool HasRootAccess);

/// <summary>Discovered game servers available to an external editor.</summary>
public sealed record ExternalIntegrationServer(Guid ServerId, string Hostname, bool IsCurrent);

/// <summary>The servers visible to the current player.</summary>
public sealed record ExternalIntegrationServerList(IReadOnlyList<ExternalIntegrationServer> Servers);
