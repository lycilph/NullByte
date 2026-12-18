using System.IO;
using NullByte.Content.Network;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>Owns the active package session and replaces it only after a complete candidate load.</summary>
public sealed class ContentSessionService : IContentSessionService
{
    private readonly ContentEditorRootResolver rootResolver;
    private ContentEditorStore store;
    private IReadOnlyList<NetworkContentValidationError> networkValidationErrors = [];
    private IReadOnlyList<ContentProblem> problems = [];
    private int validationRevision;

    public ContentSessionService(string initialContentRoot, ContentEditorRootResolver rootResolver)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(initialContentRoot);
        this.rootResolver = rootResolver ?? throw new ArgumentNullException(nameof(rootResolver));

        store = new ContentEditorStore(initialContentRoot);
        var initialLoad = store.Load();
        LoadResult = initialLoad;
        WorkingCopy = new ContentWorkingCopy(initialLoad);
        AttachWorkingCopy();
        RefreshValidation();
    }

    public event EventHandler? SessionChanged;
    public event EventHandler? ProblemsChanged;

    public ContentEditorLoadResult LoadResult { get; private set; }
    public ContentWorkingCopy WorkingCopy { get; private set; }
    public bool HasChanges => WorkingCopy.HasChanges;
    public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors => networkValidationErrors;
    public IReadOnlyList<ContentProblem> Problems => problems;
    public int ValidationRevision => validationRevision;

    /// <summary>
    /// Loads and validates a candidate package before persisting its root or replacing the active session.
    /// Any failure leaves the existing session and its working copy untouched.
    /// </summary>
    public void OpenPackage(string manifestPath)
    {
        var root = rootResolver.ValidateManifestPath(manifestPath);
        var candidateStore = new ContentEditorStore(root);
        var candidate = candidateStore.Load();
        if (candidate.HasErrors)
        {
            var errors = string.Join(Environment.NewLine,
                candidate.Files.Where(file => file.Error is not null)
                    .Select(file => $"{file.Key}: {file.Error}"));
            throw new InvalidDataException($"The selected content package could not be loaded:{Environment.NewLine}{errors}");
        }

        rootResolver.Save(root);
        store = candidateStore;
        LoadResult = candidate;
        WorkingCopy = new ContentWorkingCopy(candidate);
        AttachWorkingCopy();
        RefreshValidation();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Publishes dirty files independently. Errors block their file; warnings require acknowledgement
    /// for the exact current validation revision. A successful write advances only that file's baseline.
    /// </summary>
    public ContentPublishResult Publish(int acknowledgedValidationRevision)
    {
        var revision = ValidationRevision;
        var results = new List<ContentPublishFileResult>();

        foreach (var draft in WorkingCopy.Files.Values.Where(file => file.IsDirty))
        {
            var fileProblems = Problems.Where(problem => problem.FileKey == draft.Key).ToArray();
            if (fileProblems.Any(problem => problem.Severity == ContentProblemSeverity.Error))
            {
                results.Add(new ContentPublishFileResult(
                    draft.Key,
                    draft.SourcePath,
                    ContentPublishFileStatus.BlockedByErrors,
                    $"{fileProblems.Count(problem => problem.Severity == ContentProblemSeverity.Error)} validation error(s) block this file."));
                continue;
            }

            var warningCount = fileProblems.Count(problem => problem.Severity == ContentProblemSeverity.Warning);
            if (warningCount > 0 && acknowledgedValidationRevision != revision)
            {
                results.Add(new ContentPublishFileResult(
                    draft.Key,
                    draft.SourcePath,
                    ContentPublishFileStatus.WarningAcknowledgementRequired,
                    $"{warningCount} warning(s) require acknowledgement for the current validation result."));
                continue;
            }

            try
            {
                if (draft.CurrentDefinition is null)
                    throw new InvalidOperationException($"Content file '{draft.Key}' has no loaded definition.");

                store.PublishFile(draft.Key, draft.CurrentDefinition);
                draft.MarkPublished();
                results.Add(new ContentPublishFileResult(
                    draft.Key,
                    draft.SourcePath,
                    ContentPublishFileStatus.Published,
                    "Published successfully."));
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or InvalidOperationException or
                    System.Text.Json.JsonException or NotSupportedException or ArgumentException)
            {
                results.Add(new ContentPublishFileResult(
                    draft.Key,
                    draft.SourcePath,
                    ContentPublishFileStatus.Failed,
                    exception.Message));
            }
        }

        return new ContentPublishResult(revision, results);
    }

    private void AttachWorkingCopy()
    {
        foreach (var file in WorkingCopy.Files.Values)
            file.DefinitionChanged += OnWorkingCopyDefinitionChanged;
    }

    private void OnWorkingCopyDefinitionChanged(object? sender, EventArgs e) => RefreshValidation();

    private void RefreshValidation()
    {
        validationRevision++;

        if (!WorkingCopy.Files.TryGetValue("network", out var draft))
        {
            networkValidationErrors = [];
            problems = [];
            ProblemsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (draft.CurrentDefinition is not NetworkContentDefinition network)
        {
            networkValidationErrors = [];
            problems = draft.LoadError is null
                ? []
                : [new ContentProblem(
                    ContentProblemSeverity.Error,
                    "content.network.load",
                    draft.Key,
                    draft.SourcePath,
                    null,
                    "$",
                    draft.LoadError)];
            ProblemsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        networkValidationErrors = ContentEditorStore.ValidateNetwork(network);
        problems = networkValidationErrors
            .Select(error => new ContentProblem(
                ContentProblemSeverity.Error,
                error.Code,
                draft.Key,
                draft.SourcePath,
                ResolveItemId(network, error.Path),
                error.Path,
                error.Message))
            .ToArray();
        ProblemsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string? ResolveItemId(NetworkContentDefinition network, string path)
    {
        if (TryGetIndex(path, "servers", out var serverIndex) && serverIndex < network.Servers.Count)
            return network.Servers[serverIndex].Hostname;

        if (TryGetIndex(path, "connections", out var connectionIndex) && connectionIndex < network.Connections.Count)
        {
            var connection = network.Connections[connectionIndex];
            return $"{connection.From} → {connection.To}";
        }

        return null;
    }

    private static bool TryGetIndex(string path, string collection, out int index)
    {
        index = -1;
        var prefix = collection + "[";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var closingBracket = path.IndexOf(']', prefix.Length);
        return closingBracket > prefix.Length
            && int.TryParse(path.AsSpan(prefix.Length, closingBracket - prefix.Length), out index);
    }
}
