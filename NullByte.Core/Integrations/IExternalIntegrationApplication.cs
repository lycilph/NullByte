using NullByte.Core.GameRuntime.Commands;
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
    Task<ExternalIntegrationWorkspace?> GetWorkspaceAsync(
        Actor actor,
        CancellationToken cancellationToken = default);

    Task<DirectoryListingView?> ListDirectoryAsync(
        Actor actor,
        Guid serverId,
        string directory,
        CancellationToken cancellationToken = default);

    Task<FileContentView?> ReadFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        CancellationToken cancellationToken = default);

    Task<ExternalIntegrationFileWriteResult> WriteFileAsync(
        Actor actor,
        Guid serverId,
        string path,
        string content,
        DateTimeOffset? expectedModifiedAt,
        bool mustNotExist,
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
}

/// <summary>Current player workspace details exposed to an external editor.</summary>
public sealed record ExternalIntegrationWorkspace(
    Guid ServerId,
    string Hostname,
    string CurrentDirectory,
    double RamGb,
    bool HasRootAccess);

/// <summary>Result of an optimistic external file write.</summary>
public sealed record ExternalIntegrationFileWriteResult(
    bool Succeeded,
    string? Code,
    string? Message,
    NullByte.Core.Files.EditorFileResult? File);
