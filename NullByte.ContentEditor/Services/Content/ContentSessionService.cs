using System.IO;
using NullByte.Content.Network;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Services.Content;

/// <summary>Owns the active package session and replaces it only after a complete candidate load.</summary>
public sealed class ContentSessionService : IContentSessionService
{
    private readonly ContentEditorRootResolver rootResolver;

    public ContentSessionService(string initialContentRoot, ContentEditorRootResolver rootResolver)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(initialContentRoot);
        this.rootResolver = rootResolver ?? throw new ArgumentNullException(nameof(rootResolver));

        var initialLoad = new ContentEditorStore(initialContentRoot).Load();
        LoadResult = initialLoad;
        WorkingCopy = new ContentWorkingCopy(initialLoad);
    }

    public event EventHandler? SessionChanged;

    public ContentEditorLoadResult LoadResult { get; private set; }
    public ContentWorkingCopy WorkingCopy { get; private set; }
    public bool HasChanges => WorkingCopy.HasChanges;
    public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors =>
        WorkingCopy.GetFile("network").CurrentDefinition is NetworkContentDefinition network
            ? ContentEditorStore.ValidateNetwork(network)
            : [];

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

        // Persist only after the package has passed validation, but before exposing it as the active session.
        rootResolver.Save(root);
        LoadResult = candidate;
        WorkingCopy = new ContentWorkingCopy(candidate);
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
