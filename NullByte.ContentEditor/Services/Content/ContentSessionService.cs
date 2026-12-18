using System.IO;
using NullByte.Content.Network;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>Owns the active package session and replaces it only after a complete candidate load.</summary>
public sealed class ContentSessionService : IContentSessionService
{
    private readonly ContentEditorRootResolver rootResolver;
    private IReadOnlyList<NetworkContentValidationError> networkValidationErrors = [];
    private IReadOnlyList<ContentProblem> problems = [];

    public ContentSessionService(string initialContentRoot, ContentEditorRootResolver rootResolver)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(initialContentRoot);
        this.rootResolver = rootResolver ?? throw new ArgumentNullException(nameof(rootResolver));

        var initialLoad = new ContentEditorStore(initialContentRoot).Load();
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

    /// <summary>
    /// Loads and validates a candidate package before persisting its root or replacing the active session.
    /// Any failure leaves the existing session and its working copy untouched.
    /// </summary>
    public void OpenPackage(string manifestPath)
    {
        var root = rootResolver.ValidateManifestPath(manifestPath);
        var candidate = new ContentEditorStore(root).Load();
        if (candidate.HasErrors)
        {
            var errors = string.Join(Environment.NewLine,
                candidate.Files.Where(file => file.Error is not null)
                    .Select(file => $"{file.Key}: {file.Error}"));
            throw new InvalidDataException($"The selected content package could not be loaded:{Environment.NewLine}{errors}");
        }

        // Persist only after the package has passed loading, but before exposing it as the active session.
        rootResolver.Save(root);
        LoadResult = candidate;
        WorkingCopy = new ContentWorkingCopy(candidate);
        AttachWorkingCopy();
        RefreshValidation();
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AttachWorkingCopy()
    {
        foreach (var file in WorkingCopy.Files.Values)
            file.DefinitionChanged += OnWorkingCopyDefinitionChanged;
    }

    private void OnWorkingCopyDefinitionChanged(object? sender, EventArgs e) => RefreshValidation();

    private void RefreshValidation()
    {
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
