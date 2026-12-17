using NullByte.Core.Files;
using System.Text.Json;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.Integrations;
using NullByte.Core.Scripting;

namespace NullByte.Infrastructure.Integrations;

/// <summary>Maps the versioned JSON protocol to transport-independent Core use cases.</summary>
internal sealed class ExternalIntegrationProtocolHandler(IExternalIntegrationApplication application)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] SupportedCapabilities =
    [
        "workspace.get",
        "servers.list",
        "files.list",
        "files.read",
        "files.write",
        "files.createDirectory",
        "files.delete",
        "files.rename",
        "files.changed",
        "workspace.reset",
        "language.completion",
        "language.hover",
        "language.signatureHelp",
        "language.definition",
        "language.diagnostics",
        "language.ramCost",
        "scripts.run"
    ];

    public IDisposable SubscribeToEvents(Action<GameEvent> handler, Action? onSessionChanged = null) =>
        application.SubscribeToEvents(handler, onSessionChanged);

    public async Task<ExternalIntegrationInitialization> GetInitializationInfoAsync(
        Actor actor,
        CancellationToken cancellationToken,
        int protocolMinor = 2)
    {
        var workspace = await application.GetWorkspaceAsync(actor, cancellationToken).ConfigureAwait(false);
        var capabilities = SupportedCapabilities.Where(capability => capability switch
        {
            "files.changed" or "workspace.reset" => protocolMinor >= 1,
            "language.diagnostics" => protocolMinor >= 2,
            "files.createDirectory" or "files.delete" or "files.rename" or "scripts.run" => protocolMinor >= 3,
            _ => true
        }).ToArray();
        return new ExternalIntegrationInitialization(workspace is not null, capabilities);
    }

    public async Task<ExternalIntegrationProtocolResult> HandleAsync(
        string method,
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        try
        {
            return method switch
            {
                "workspace.get" => await GetWorkspaceAsync(actor, cancellationToken).ConfigureAwait(false),
                "servers.list" => await ListServersAsync(actor, cancellationToken).ConfigureAwait(false),
                "files.list" => await ListFilesAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "files.read" => await ReadFileAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "files.write" => await WriteFileAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "files.createDirectory" => await ManageFileSystemAsync(parameters, actor, EditorFileSystemOperation.CreateDirectory, cancellationToken).ConfigureAwait(false),
                "files.delete" => await ManageFileSystemAsync(parameters, actor, EditorFileSystemOperation.Delete, cancellationToken).ConfigureAwait(false),
                "files.rename" => await ManageFileSystemAsync(parameters, actor, EditorFileSystemOperation.Move, cancellationToken).ConfigureAwait(false),
                "language.completion" => await GetCompletionsAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "language.hover" => await GetHoverAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "language.signatureHelp" => await GetSignatureHelpAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "language.definition" => await GetDefinitionAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "language.diagnostics" => await GetDiagnosticsAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "language.ramCost" => await GetRamCostAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                "scripts.run" => await RunScriptAsync(parameters, actor, cancellationToken).ConfigureAwait(false),
                _ => ExternalIntegrationProtocolResult.Error(
                    "method-not-found",
                    $"Unknown method '{method}'.")
            };
        }
        catch (UnauthorizedAccessException exception)
        {
            return ExternalIntegrationProtocolResult.Error("unauthorized", exception.Message);
        }
        catch (ArgumentException exception)
        {
            return ExternalIntegrationProtocolResult.Error("invalid-params", exception.Message);
        }
        catch (JsonException exception)
        {
            return ExternalIntegrationProtocolResult.Error("invalid-params", exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return ExternalIntegrationProtocolResult.Error("operation-failed", exception.Message);
        }
    }

    private async Task<ExternalIntegrationProtocolResult> ListServersAsync(
        Actor actor,
        CancellationToken cancellationToken)
    {
        var servers = await application.ListServersAsync(actor, cancellationToken).ConfigureAwait(false);
        return ExternalIntegrationProtocolResult.Success(servers);
    }

    private async Task<ExternalIntegrationProtocolResult> GetWorkspaceAsync(
        Actor actor,
        CancellationToken cancellationToken)
    {
        var workspace = await application.GetWorkspaceAsync(actor, cancellationToken).ConfigureAwait(false);
        return workspace is null
            ? ExternalIntegrationProtocolResult.Error("player-not-connected", "The player is not connected to a server.")
            : ExternalIntegrationProtocolResult.Success(workspace);
    }

    private async Task<ExternalIntegrationProtocolResult> ListFilesAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<DirectoryParameters>(parameters);
        var listing = await application.ListDirectoryAsync(
            actor, request.ServerId, request.Directory ?? string.Empty, cancellationToken).ConfigureAwait(false);
        return listing.IsSuccess
            ? ExternalIntegrationProtocolResult.Success(listing.Value)
            : ExternalIntegrationProtocolResult.Error(
                listing.Code ?? "directory-not-found",
                listing.Message ?? "The requested directory does not exist or is not accessible.");
    }

    private async Task<ExternalIntegrationProtocolResult> ReadFileAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<FileParameters>(parameters);
        var file = await application.ReadFileAsync(
            actor, request.ServerId, request.Path ?? string.Empty, cancellationToken).ConfigureAwait(false);
        return file.IsSuccess
            ? ExternalIntegrationProtocolResult.Success(file.Value)
            : ExternalIntegrationProtocolResult.Error(
                file.Code ?? "file-not-found",
                file.Message ?? "The requested file does not exist or is not accessible.");
    }

    private async Task<ExternalIntegrationProtocolResult> WriteFileAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<WriteFileParameters>(parameters);
        if (request.Content is null)
            return ExternalIntegrationProtocolResult.Error("invalid-params", "File content is required.");

        var result = await application.WriteFileAsync(
            actor,
            request.ServerId,
            request.Path ?? string.Empty,
            request.Content,
            request.ExpectedModifiedAt,
            request.MustNotExist,
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? ExternalIntegrationProtocolResult.Success(result.Value)
            : ExternalIntegrationProtocolResult.Error(
                result.Code ?? "file-write-failed",
                result.Message ?? "The file could not be saved.");
    }

    private async Task<ExternalIntegrationProtocolResult> ManageFileSystemAsync(
        JsonElement parameters,
        Actor actor,
        EditorFileSystemOperation operation,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<FileSystemMutationParameters>(parameters);
        var path = Required(request.Path, "path");
        var destinationPath = operation == EditorFileSystemOperation.Move
            ? Required(request.DestinationPath, "destinationPath")
            : null;
        var result = await application.ManageFileSystemAsync(
            actor,
            request.ServerId,
            operation,
            path,
            destinationPath,
            request.Recursive,
            cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? ExternalIntegrationProtocolResult.Success(result.Value)
            : ExternalIntegrationProtocolResult.Error(
                result.Code ?? "file-system-operation-failed",
                result.Message ?? "The filesystem operation could not be completed.");
    }

    private async Task<ExternalIntegrationProtocolResult> GetCompletionsAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, triggerKind, triggerCharacter) = MapLanguageParameters(request);
        var result = await application.GetCompletionsAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.CaretOffset, request.DocumentVersion, triggerKind, triggerCharacter,
            openDocuments, cancellationToken).ConfigureAwait(false);
        return ExternalIntegrationProtocolResult.Success(result);
    }

    private async Task<ExternalIntegrationProtocolResult> GetHoverAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, _, _) = MapLanguageParameters(request);
        var result = await application.GetHoverAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.CaretOffset, request.DocumentVersion, openDocuments, cancellationToken).ConfigureAwait(false);
        return ExternalIntegrationProtocolResult.Success(result);
    }

    private async Task<ExternalIntegrationProtocolResult> GetSignatureHelpAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, _, _) = MapLanguageParameters(request);
        var result = await application.GetSignatureHelpAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.CaretOffset, request.DocumentVersion, openDocuments, cancellationToken).ConfigureAwait(false);
        return ExternalIntegrationProtocolResult.Success(result);
    }

    private async Task<ExternalIntegrationProtocolResult> GetDefinitionAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, _, _) = MapLanguageParameters(request);
        var result = await application.GetDefinitionAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.CaretOffset, request.DocumentVersion, openDocuments, cancellationToken).ConfigureAwait(false);
        return ExternalIntegrationProtocolResult.Success(result);
    }

    private async Task<ExternalIntegrationProtocolResult> GetDiagnosticsAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, _, _) = MapLanguageParameters(request);
        var result = await application.GetDiagnosticsAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.DocumentVersion, openDocuments, cancellationToken).ConfigureAwait(false);
        var diagnostics = result.Select(diagnostic => new ExternalIntegrationDiagnostic(
            diagnostic.Id,
            diagnostic.Message,
            diagnostic.Severity == ScriptDiagnosticSeverity.Error ? "error" : "warning",
            diagnostic.Line,
            diagnostic.Column,
            diagnostic.File,
            diagnostic.EndLine,
            diagnostic.EndColumn)).ToArray();
        return ExternalIntegrationProtocolResult.Success(diagnostics);
    }

    private async Task<ExternalIntegrationProtocolResult> GetRamCostAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<LanguageParameters>(parameters);
        var (openDocuments, _, _) = MapLanguageParameters(request);
        var result = await application.GetRamCostAsync(
            actor, request.ServerId, Required(request.DocumentId, "documentId"),
            Required(request.FileName, "fileName"), Required(request.SourceText, "sourceText"),
            request.DocumentVersion, openDocuments, cancellationToken).ConfigureAwait(false);
        var diagnostics = result.Diagnostics.Select(diagnostic => new ExternalIntegrationDiagnostic(
            diagnostic.Id,
            diagnostic.Message,
            diagnostic.Severity == ScriptDiagnosticSeverity.Error ? "error" : "warning",
            diagnostic.Line,
            diagnostic.Column,
            diagnostic.File,
            diagnostic.EndLine,
            diagnostic.EndColumn)).ToArray();
        return ExternalIntegrationProtocolResult.Success(new ExternalIntegrationRamCost(
            result.TotalGb,
            result.Breakdown,
            diagnostics));
    }

    private async Task<ExternalIntegrationProtocolResult> RunScriptAsync(
        JsonElement parameters,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var request = Deserialize<RunScriptParameters>(parameters);
        var fileName = Required(request.FileName, "fileName");
        var arguments = request.Arguments ?? [];
        if (arguments.Any(argument => argument is null))
            return ExternalIntegrationProtocolResult.Error("invalid-params", "Script arguments cannot contain null values.");

        var result = await application.RunScriptAsync(
            actor,
            request.ServerId,
            fileName,
            arguments,
            cancellationToken).ConfigureAwait(false);
        var diagnostics = result.Diagnostics.Select(diagnostic => new ExternalIntegrationDiagnostic(
            diagnostic.Id,
            diagnostic.Message,
            diagnostic.Severity == ScriptDiagnosticSeverity.Error ? "error" : "warning",
            diagnostic.Line,
            diagnostic.Column,
            diagnostic.File,
            diagnostic.EndLine,
            diagnostic.EndColumn)).ToArray();
        return ExternalIntegrationProtocolResult.Success(new ExternalIntegrationScriptStart(
            result.Succeeded,
            result.Pid,
            result.FailureMessage,
            diagnostics));
    }

    private static (IReadOnlyList<ScriptSourceFile> OpenDocuments, ScriptCompletionTriggerKind TriggerKind, char? TriggerCharacter)
        MapLanguageParameters(LanguageParameters request)
    {
        var openDocuments = (request.OpenDocuments ?? [])
            .Select(document => new ScriptSourceFile(
                Required(document.Path, "openDocuments.path"),
                Required(document.SourceText, "openDocuments.sourceText")))
            .ToArray();

        var triggerKind = ScriptCompletionTriggerKind.Invoke;
        if (!string.IsNullOrWhiteSpace(request.TriggerKind) &&
            !Enum.TryParse(request.TriggerKind, ignoreCase: true, out triggerKind))
        {
            throw new ArgumentException("The completion trigger kind is not supported.");
        }

        char? triggerCharacter = null;
        if (!string.IsNullOrEmpty(request.TriggerCharacter))
        {
            if (request.TriggerCharacter.Length != 1)
                throw new ArgumentException("The completion trigger character must contain exactly one character.");
            triggerCharacter = request.TriggerCharacter[0];
        }

        return (openDocuments, triggerKind, triggerCharacter);
    }

    private static T Deserialize<T>(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object)
            throw new JsonException("The method parameters must be a JSON object.");

        return parameters.Deserialize<T>(JsonOptions)
            ?? throw new JsonException("The method parameters are missing or invalid.");
    }

    private static string Required(string? value, string name) =>
        !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"The '{name}' parameter is required.");

    private sealed record DirectoryParameters(Guid ServerId, string? Directory);
    private sealed record FileParameters(Guid ServerId, string? Path);
    private sealed record WriteFileParameters(
        Guid ServerId,
        string? Path,
        string? Content,
        DateTimeOffset? ExpectedModifiedAt,
        bool MustNotExist);
    private sealed record FileSystemMutationParameters(
        Guid ServerId,
        string? Path,
        string? DestinationPath,
        bool Recursive);
    private sealed record RunScriptParameters(Guid ServerId, string? FileName, string[]? Arguments);
    private sealed record LanguageParameters(
        Guid ServerId,
        string? DocumentId,
        string? FileName,
        string? SourceText,
        int CaretOffset,
        long DocumentVersion,
        string? TriggerKind,
        string? TriggerCharacter,
        List<SourceFileParameters>? OpenDocuments);
    private sealed record SourceFileParameters(string? Path, string? SourceText);
}

internal sealed record ExternalIntegrationInitialization(
    bool GameReady,
    IReadOnlyList<string> Capabilities);

internal sealed record ExternalIntegrationDiagnostic(
    string Id,
    string Message,
    string Severity,
    int Line,
    int Column,
    string? File,
    int EndLine,
    int EndColumn);

internal sealed record ExternalIntegrationRamCost(
    double? TotalGb,
    IReadOnlyList<ScriptRamCostComponent> Breakdown,
    IReadOnlyList<ExternalIntegrationDiagnostic> Diagnostics);

internal sealed record ExternalIntegrationScriptStart(
    bool Succeeded,
    int Pid,
    string? FailureMessage,
    IReadOnlyList<ExternalIntegrationDiagnostic> Diagnostics);

internal sealed record ExternalIntegrationProtocolResult(
    bool IsSuccess,
    object? Value,
    string? ErrorCode,
    string? ErrorMessage)
{
    public static ExternalIntegrationProtocolResult Success(object? value) =>
        new(true, value, null, null);

    public static ExternalIntegrationProtocolResult Error(string code, string message) =>
        new(false, null, code, message);
}
