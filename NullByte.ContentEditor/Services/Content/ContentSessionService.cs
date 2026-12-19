using System.IO;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.Content.Narrative;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>Owns the active package session and replaces it only after a complete candidate load.</summary>
public sealed class ContentSessionService : IContentSessionService
{
    private readonly ContentEditorRootResolver rootResolver;
    private readonly List<ContentOutputEntry> outputEntries = [];
    private ContentEditorStore store;
    private IReadOnlyList<NetworkContentValidationError> networkValidationErrors = [];
    private IReadOnlyList<ContentProblem> problems = [];
    private int validationRevision;
    private bool publishRequiresReload;

    public ContentSessionService(string initialContentRoot, ContentEditorRootResolver rootResolver)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(initialContentRoot);
        this.rootResolver = rootResolver ?? throw new ArgumentNullException(nameof(rootResolver));

        store = new ContentEditorStore(initialContentRoot);
        var initialLoad = store.Load();
        LoadResult = initialLoad;
        WorkingCopy = new ContentWorkingCopy(initialLoad);
        AttachWorkingCopy();
        AddOutput("Load", $"Loaded {initialLoad.Root.ContentId} {initialLoad.Root.ContentVersion} from {initialLoad.Root.Path}.");
        RefreshValidation();
    }

    public event EventHandler? SessionChanged;
    public event EventHandler? ProblemsChanged;
    public event EventHandler? OutputChanged;

    public ContentEditorLoadResult LoadResult { get; private set; }
    public ContentWorkingCopy WorkingCopy { get; private set; }
    public bool HasChanges => WorkingCopy.HasChanges;
    public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors => networkValidationErrors;
    public IReadOnlyList<ContentFactVocabularyEntry> FactVocabulary => ContentEditorStore.GetFactVocabulary();
    public IReadOnlyList<ContentProblem> Problems => problems;
    public IReadOnlyList<ContentOutputEntry> OutputEntries => outputEntries;
    public int ValidationRevision => validationRevision;

    /// <summary>
    /// Loads and validates a candidate package before persisting its root or replacing the active session.
    /// Any failure leaves the existing session and its working copy untouched.
    /// </summary>
    public void OpenPackage(string manifestPath)
    {
        try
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
            publishRequiresReload = false;
            AttachWorkingCopy();
            AddOutput("Load", $"Opened {candidate.Root.ContentId} {candidate.Root.ContentVersion} from {candidate.Root.Path}.");
            RefreshValidation();
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            AddOutput("Load failed", exception.Message);
            throw;
        }
    }

    /// <summary>
    /// Publishes dirty files independently. Errors block their file; warnings require acknowledgement
    /// for the exact current validation revision. External conflicts require reloading the package.
    /// </summary>
    public ContentPublishResult Publish(int acknowledgedValidationRevision)
    {
        var revision = ValidationRevision;
        var results = new List<ContentPublishFileResult>();
        var dirtyFiles = WorkingCopy.Files.Values.Where(file => file.IsDirty).ToArray();

        if (dirtyFiles.Length == 0)
        {
            AddOutput("Publish", "No dirty files to publish.");
            return new ContentPublishResult(revision, results);
        }

        if (publishRequiresReload || store.HasManifestChanged(LoadResult))
        {
            publishRequiresReload = true;
            const string message = "The content manifest identity, version or file mapping changed outside the editor. Reload the package before publishing.";
            foreach (var draft in dirtyFiles)
                results.Add(new ContentPublishFileResult(draft.Key, draft.SourcePath, ContentPublishFileStatus.Conflict, message));
            AddOutput("Conflict", message);
            return new ContentPublishResult(revision, results);
        }

        foreach (var draft in dirtyFiles)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(draft.SourceContentHash) &&
                    string.Equals(store.GetSourceContentHash(draft.Key), draft.SourceContentHash, StringComparison.Ordinal))
                    continue;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A missing or unreadable source file is also an external conflict.
            }

            publishRequiresReload = true;
            var message = $"Content file '{draft.Key}' changed outside the editor or is no longer available. Reload the package before publishing.";
            AddOutput("Conflict", message);
            break;
        }

        if (publishRequiresReload)
        {
            foreach (var draft in dirtyFiles)
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.Conflict,
                    "A source file changed outside the editor. Reload the package before publishing."));
            return new ContentPublishResult(revision, results);
        }

        foreach (var draft in dirtyFiles)
        {
            if (publishRequiresReload)
            {
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.Conflict,
                    "Another source conflict was detected. Reload the package before publishing."));
                continue;
            }

            var fileProblems = Problems.Where(problem => problem.FileKey == draft.Key).ToArray();
            if (fileProblems.Any(problem => problem.Severity == ContentProblemSeverity.Error))
            {
                var message = $"{fileProblems.Count(problem => problem.Severity == ContentProblemSeverity.Error)} validation error(s) block this file.";
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.BlockedByErrors, message));
                AddOutput("Publish blocked", $"{draft.Key}: {message}");
                continue;
            }

            var warningCount = fileProblems.Count(problem => problem.Severity == ContentProblemSeverity.Warning);
            if (warningCount > 0 && acknowledgedValidationRevision != revision)
            {
                var message = $"{warningCount} warning(s) require acknowledgement for the current validation result.";
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.WarningAcknowledgementRequired, message));
                AddOutput("Warning acknowledgement required", $"{draft.Key}: {message}");
                continue;
            }

            try
            {
                if (draft.CurrentDefinition is null)
                    throw new InvalidOperationException($"Content file '{draft.Key}' has no loaded definition.");
                if (string.IsNullOrWhiteSpace(draft.SourceContentHash))
                    throw new ContentSourceConflictException(draft.Key, draft.SourcePath);

                var newHash = store.PublishFile(draft.Key, draft.CurrentDefinition, draft.SourceContentHash);
                draft.MarkPublished(newHash);
                const string message = "Published successfully.";
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.Published, message));
                AddOutput("Published", $"{draft.Key}: {message}");
            }
            catch (ContentSourceConflictException exception)
            {
                publishRequiresReload = true;
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.Conflict, exception.Message));
                AddOutput("Conflict", exception.Message);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or InvalidOperationException or
                    System.Text.Json.JsonException or NotSupportedException or ArgumentException)
            {
                results.Add(new ContentPublishFileResult(
                    draft.Key, draft.SourcePath, ContentPublishFileStatus.Failed, exception.Message));
                AddOutput("Publish failed", $"{draft.Key}: {exception.Message}");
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
        List<ContentProblem> currentProblems = [];

        if (WorkingCopy.Files.TryGetValue("network", out var networkDraft))
        {
            if (networkDraft.CurrentDefinition is NetworkContentDefinition network)
            {
                networkValidationErrors = ContentEditorStore.ValidateNetwork(network);
                currentProblems.AddRange(networkValidationErrors.Select(error => new ContentProblem(
                    ContentProblemSeverity.Error, error.Code, networkDraft.Key, networkDraft.SourcePath,
                    ResolveItemId(network, error.Path), error.Path, error.Message)));
                currentProblems.AddRange(FindUnreachableServerWarnings(network, networkDraft));
            }
            else
            {
                networkValidationErrors = [];
                if (networkDraft.LoadError is not null)
                    currentProblems.Add(new ContentProblem(
                        ContentProblemSeverity.Error, "content.network.load", networkDraft.Key,
                        networkDraft.SourcePath, null, "$", networkDraft.LoadError));
            }
        }
        else
        {
            networkValidationErrors = [];
        }

        if (WorkingCopy.Files.TryGetValue("progression", out var progressionDraft))
        {
            if (progressionDraft.CurrentDefinition is ProgressionContentDefinition progression)
            {
                var narrativeEvents = WorkingCopy.Files.TryGetValue("narrativeEvents", out var narrativeDraft)
                    ? narrativeDraft.CurrentDefinition as NarrativeEventContentDefinition
                    : null;
                var progressionErrors = ContentEditorStore.ValidateProgression(progression, narrativeEvents);
                currentProblems.AddRange(progressionErrors.Select(error => new ContentProblem(
                    ContentProblemSeverity.Error, error.Code, progressionDraft.Key, progressionDraft.SourcePath,
                    ResolveProgressionItemId(progression, error.Path), error.Path, error.Message)));
            }
            else if (progressionDraft.LoadError is not null)
            {
                currentProblems.Add(new ContentProblem(
                    ContentProblemSeverity.Error, "content.progression.load", progressionDraft.Key,
                    progressionDraft.SourcePath, null, "$", progressionDraft.LoadError));
            }
        }

        problems = currentProblems;
        AddOutput("Validation",
            $"Content validation completed: {problems.Count(problem => problem.Severity == ContentProblemSeverity.Error)} error(s), {problems.Count(problem => problem.Severity == ContentProblemSeverity.Warning)} warning(s).");
        ProblemsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string? ResolveProgressionItemId(ProgressionContentDefinition progression, string path)
    {
        if (TryGetIndex(path, "capabilities", out var capabilityIndex)
            && capabilityIndex < (progression.Capabilities?.Count ?? 0))
            return progression.Capabilities?[capabilityIndex]?.Id;

        if (TryGetIndex(path, "programs", out var programIndex)
            && programIndex < (progression.Programs?.Count ?? 0))
            return progression.Programs?[programIndex]?.Id;

        if (TryGetIndex(path, "systems", out var systemIndex)
            && systemIndex < (progression.Systems?.Count ?? 0))
            return progression.Systems?[systemIndex]?.Id;

        if (TryGetIndex(path, "milestones", out var milestoneIndex)
            && milestoneIndex < (progression.Milestones?.Count ?? 0))
            return progression.Milestones?[milestoneIndex]?.Id;

        return null;
    }

    private static IReadOnlyList<ContentProblem> FindUnreachableServerWarnings(
        NetworkContentDefinition network,
        ContentFileDraft draft)
    {
        var servers = network.Servers ?? [];
        var connections = network.Connections ?? [];
        var homeServers = servers.Where(server => server?.IsHomeServer == true).ToArray();
        if (homeServers.Length != 1 || string.IsNullOrWhiteSpace(homeServers[0].Hostname))
            return [];

        Dictionary<string, HashSet<string>> adjacency = new(StringComparer.OrdinalIgnoreCase);
        foreach (var server in servers)
        {
            if (server is null || string.IsNullOrWhiteSpace(server.Hostname))
                continue;
            adjacency.TryAdd(server.Hostname.Trim(), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        foreach (var connection in connections)
        {
            if (connection is null)
                continue;

            var fromName = connection.From?.Trim() ?? string.Empty;
            var toName = connection.To?.Trim() ?? string.Empty;
            if (fromName.Length == 0 || toName.Length == 0 ||
                !adjacency.TryGetValue(fromName, out var from) ||
                !adjacency.TryGetValue(toName, out var to))
                continue;
            from.Add(toName);
            to.Add(fromName);
        }

        var reachable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>();
        pending.Enqueue(homeServers[0].Hostname.Trim());
        while (pending.TryDequeue(out var hostname))
        {
            if (!reachable.Add(hostname) || !adjacency.TryGetValue(hostname, out var neighbors))
                continue;
            foreach (var neighbor in neighbors)
                pending.Enqueue(neighbor);
        }

        return servers
            .Select((server, index) => (server, index))
            .Where(item => item.server is not null &&
                !string.IsNullOrWhiteSpace(item.server.Hostname) &&
                !reachable.Contains(item.server.Hostname.Trim()))
            .Select(item => new ContentProblem(
                ContentProblemSeverity.Warning,
                "editor.network.server.unreachable",
                draft.Key,
                draft.SourcePath,
                item.server!.Hostname,
                $"servers[{item.index}]",
                $"Server '{item.server!.Hostname}' is not reachable from the home server."))
            .ToArray();
    }

    private void AddOutput(string category, string message)
    {
        outputEntries.Add(new ContentOutputEntry(DateTimeOffset.UtcNow, category, message));
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string? ResolveItemId(NetworkContentDefinition network, string path)
    {
        if (network.Servers is { } servers &&
            TryGetIndex(path, "servers", out var serverIndex) &&
            serverIndex < servers.Count &&
            servers[serverIndex] is { } server)
            return server.Hostname;

        if (network.Connections is { } connections &&
            TryGetIndex(path, "connections", out var connectionIndex) &&
            connectionIndex < connections.Count &&
            connections[connectionIndex] is { } connection)
            return $"{connection.From} → {connection.To}";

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
