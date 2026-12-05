using System.Text.Json;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.Core.Content;

namespace NullByte.Infrastructure.Content;

/// <summary>
/// Loads and validates one authored content set from a manifest and its referenced files.
/// Filesystem access and JSON mechanics remain outside the Content assembly.
/// </summary>
public sealed class GameContentLoader : IAuthoredContentLoader
{
    private readonly string contentDirectory;
    private readonly NetworkContentValidator networkValidator = new();
    private readonly ProgressionContentValidator progressionValidator = new();

    public GameContentLoader(string? contentDirectory = null)
    {
        var configuredDirectory = string.IsNullOrWhiteSpace(contentDirectory)
            ? Path.Combine(AppContext.BaseDirectory, "Content")
            : contentDirectory;

        this.contentDirectory = Path.GetFullPath(configuredDirectory);
    }

    public string ContentDirectory => contentDirectory;

    public async Task<AuthoredContentLoadResult> LoadAndValidateAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await LoadAsync(cancellationToken).ConfigureAwait(false);
            return new AuthoredContentLoadResult(
                true,
                contentDirectory,
                content.ContentId,
                content.ContentVersion,
                content.Network.Servers.Count,
                content.Network.Connections.Count,
                content.Progression.Capabilities?.Count ?? 0,
                content.Progression.Systems?.Count ?? 0,
                content.Progression.Milestones?.Count ?? 0,
                content.Progression.Programs?.Count ?? 0,
                []);
        }
        catch (ContentLoadException exception)
        {
            return new AuthoredContentLoadResult(
                false,
                contentDirectory,
                null,
                null,
                0,
                0,
                0,
                0,
                0,
                0,
                exception.Diagnostics
                    .Select(diagnostic => new AuthoredContentLoadDiagnostic(
                        diagnostic.Code,
                        diagnostic.File,
                        diagnostic.Path,
                        diagnostic.Message))
                    .ToArray());
        }
    }

    public async Task<LoadedGameContent> LoadAsync(CancellationToken cancellationToken = default)
    {
        var diagnostics = new List<ContentLoadDiagnostic>();
        var manifestPath = Path.Combine(contentDirectory, ContentLoadOptions.ManifestFileName);

        if (!File.Exists(manifestPath))
        {
            Add(diagnostics, "content.manifest.missing", ContentLoadOptions.ManifestFileName, "$",
                $"Content manifest was not found at '{manifestPath}'.");
            throw new ContentLoadException(diagnostics);
        }

        ContentManifestDto? manifest;
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath, cancellationToken).ConfigureAwait(false);
            manifest = JsonSerializer.Deserialize<ContentManifestDto>(json, ContentLoadOptions.Json);
            if (manifest is null)
                Add(diagnostics, "content.manifest.empty", ContentLoadOptions.ManifestFileName, "$", "The content manifest is empty.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (JsonException exception)
        {
            Add(diagnostics, "content.manifest.invalid", ContentLoadOptions.ManifestFileName, "$", exception.Message);
            throw new ContentLoadException(diagnostics);
        }
        catch (IOException exception)
        {
            Add(diagnostics, "content.file.readFailed", ContentLoadOptions.ManifestFileName, "$", exception.Message);
            throw new ContentLoadException(diagnostics);
        }
        catch (UnauthorizedAccessException exception)
        {
            Add(diagnostics, "content.file.accessDenied", ContentLoadOptions.ManifestFileName, "$", exception.Message);
            throw new ContentLoadException(diagnostics);
        }

        if (manifest is null)
            throw new ContentLoadException(diagnostics);

        if (!ValidateFormatVersion(manifest.FormatVersion, diagnostics))
            throw new ContentLoadException(diagnostics);

        ValidateManifestMetadata(manifest, diagnostics);
        if (diagnostics.Count > 0)
            throw new ContentLoadException(diagnostics);

        var networkPath = ResolveContentFile(manifest.Network, "network", diagnostics);
        var progressionPath = ResolveContentFile(manifest.Progression, "progression", diagnostics);
        if (diagnostics.Count > 0)
            throw new ContentLoadException(diagnostics);

        var network = await ReadDefinitionAsync<NetworkContentDefinition>(
            networkPath!, manifest.Network!, "network", diagnostics, cancellationToken).ConfigureAwait(false);
        var progression = await ReadDefinitionAsync<ProgressionContentDefinition>(
            progressionPath!, manifest.Progression!, "progression", diagnostics, cancellationToken).ConfigureAwait(false);

        if (network is not null)
            ValidateNetwork(network, manifest.Network!, diagnostics);

        if (progression is not null)
        {
            foreach (var error in progressionValidator.Validate(progression))
                Add(diagnostics, error.Code, manifest.Progression!, error.Path, error.Message);
        }

        if (diagnostics.Count > 0 || network is null || progression is null)
            throw new ContentLoadException(diagnostics);

        return new LoadedGameContent(manifest.ContentId!, manifest.ContentVersion!, network, progression);
    }

    private static bool ValidateFormatVersion(
        int? formatVersion,
        ICollection<ContentLoadDiagnostic> diagnostics)
    {
        if (formatVersion is null)
        {
            Add(diagnostics, "content.version.required", ContentLoadOptions.ManifestFileName, "formatVersion",
                "The content manifest must declare a formatVersion.");
            return false;
        }

        // Version 1 is the initial schema. Keep this dispatch explicit; add ordered
        // migration steps here only when a real historical format needs support.
        if (formatVersion == ContentLoadOptions.CurrentFormatVersion)
            return true;

        if (formatVersion < ContentLoadOptions.CurrentFormatVersion)
        {
            Add(diagnostics, "content.version.legacyUnsupported", ContentLoadOptions.ManifestFileName, "formatVersion",
                $"Content format version {formatVersion} is older than the supported version {ContentLoadOptions.CurrentFormatVersion}. No legacy content migrations are currently available.");
        }
        else
        {
            Add(diagnostics, "content.version.futureUnsupported", ContentLoadOptions.ManifestFileName, "formatVersion",
                $"Content format version {formatVersion} is newer than the supported version {ContentLoadOptions.CurrentFormatVersion}.");
        }

        return false;
    }

    private static void ValidateManifestMetadata(
        ContentManifestDto manifest,
        ICollection<ContentLoadDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(manifest.ContentId))
        {
            Add(diagnostics, "content.manifest.identity.required", ContentLoadOptions.ManifestFileName, "contentId",
                "The content set must declare a non-empty contentId.");
        }
        else if (!string.Equals(manifest.ContentId, manifest.ContentId.Trim(), StringComparison.Ordinal))
        {
            Add(diagnostics, "content.manifest.identity.invalid", ContentLoadOptions.ManifestFileName, "contentId",
                "The contentId must not contain leading or trailing whitespace.");
        }

        if (string.IsNullOrWhiteSpace(manifest.ContentVersion))
        {
            Add(diagnostics, "content.manifest.version.required", ContentLoadOptions.ManifestFileName, "contentVersion",
                "The content set must declare a non-empty contentVersion.");
        }
        else if (!string.Equals(manifest.ContentVersion, manifest.ContentVersion.Trim(), StringComparison.Ordinal))
        {
            Add(diagnostics, "content.manifest.version.invalid", ContentLoadOptions.ManifestFileName, "contentVersion",
                "The contentVersion must not contain leading or trailing whitespace.");
        }
    }

    private string? ResolveContentFile(
        string? relativePath,
        string field,
        ICollection<ContentLoadDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath) ||
            relativePath.StartsWith("/", StringComparison.Ordinal) ||
            relativePath.StartsWith('\\') ||
            (relativePath.Length >= 2 && char.IsAsciiLetter(relativePath[0]) && relativePath[1] == ':') ||
            relativePath.Contains(':') ||
            relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).Any(segment => segment == ".."))
        {
            Add(diagnostics, "content.manifest.path.invalid", ContentLoadOptions.ManifestFileName, field,
                "The manifest must reference a non-empty relative path contained within the content directory.");
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(Path.Combine(contentDirectory, relativePath));
        }
        catch (ArgumentException)
        {
            Add(diagnostics, "content.manifest.path.invalid", ContentLoadOptions.ManifestFileName, field,
                "The manifest contains an invalid content file path.");
            return null;
        }
        catch (NotSupportedException)
        {
            Add(diagnostics, "content.manifest.path.invalid", ContentLoadOptions.ManifestFileName, field,
                "The manifest contains an unsupported content file path.");
            return null;
        }

        var rootPrefix = Path.EndsInDirectorySeparator(contentDirectory)
            ? contentDirectory
            : contentDirectory + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!fullPath.StartsWith(rootPrefix, comparison))
        {
            Add(diagnostics, "content.manifest.path.invalid", ContentLoadOptions.ManifestFileName, field,
                "The referenced file must remain inside the content directory.");
            return null;
        }

        if (ContainsReparsePoint(fullPath, field, diagnostics))
            return null;

        return fullPath;
    }

    private bool ContainsReparsePoint(
        string fullPath,
        string field,
        ICollection<ContentLoadDiagnostic> diagnostics)
    {
        var relativePath = Path.GetRelativePath(contentDirectory, fullPath);
        var currentPath = contentDirectory;

        // Check each existing component, not only the final file: a directory junction
        // or symbolic link can redirect a later path component outside the content root.
        foreach (var segment in relativePath.Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            currentPath = Path.Combine(currentPath, segment);

            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(currentPath);
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or DirectoryNotFoundException)
            {
                // A not-yet-existing leaf is reported by the normal file-loading path.
                // No later path component can exist below a missing parent.
                break;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                Add(diagnostics, "content.manifest.path.unavailable", ContentLoadOptions.ManifestFileName, field,
                    "The referenced path could not be checked for symbolic links or reparse points.");
                return true;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                Add(diagnostics, "content.manifest.path.reparsePoint", ContentLoadOptions.ManifestFileName, field,
                    "The manifest cannot reference symbolic links or reparse points inside the content directory.");
                return true;
            }
        }

        return false;
    }

    private async Task<T?> ReadDefinitionAsync<T>(
        string fullPath,
        string relativePath,
        string rootPath,
        ICollection<ContentLoadDiagnostic> diagnostics,
        CancellationToken cancellationToken)
        where T : class
    {
        if (!File.Exists(fullPath))
        {
            Add(diagnostics, "content.file.missing", relativePath, "$", $"Required content file '{relativePath}' was not found.");
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(fullPath, cancellationToken).ConfigureAwait(false);
            var definition = JsonSerializer.Deserialize<T>(json, ContentLoadOptions.Json);
            if (definition is null)
                Add(diagnostics, "content.document.empty", relativePath, "$", $"The {rootPath} content document is empty.");
            return definition;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (JsonException exception)
        {
            Add(diagnostics, "content.document.invalid", relativePath, "$", exception.Message);
        }
        catch (IOException exception)
        {
            Add(diagnostics, "content.file.readFailed", relativePath, "$", exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            Add(diagnostics, "content.file.accessDenied", relativePath, "$", exception.Message);
        }
        catch (NotSupportedException exception)
        {
            Add(diagnostics, "content.document.invalid", relativePath, "$", exception.Message);
        }

        return null;
    }

    private void ValidateNetwork(
        NetworkContentDefinition network,
        string file,
        ICollection<ContentLoadDiagnostic> diagnostics)
    {
        if (network.Servers is null)
        {
            Add(diagnostics, "network.collection.required", file, "servers", "The server collection is required.");
            return;
        }

        if (network.Connections is null)
        {
            Add(diagnostics, "network.collection.required", file, "connections", "The connection collection is required.");
            return;
        }

        var hasUnsafeStructure = false;
        for (var index = 0; index < network.Servers.Count; index++)
        {
            var server = network.Servers[index];
            if (server is null)
            {
                Add(diagnostics, "network.definition.required", file, $"servers[{index}]", "A server definition is required.");
                hasUnsafeStructure = true;
            }
            else if (server.Ports is null)
            {
                Add(diagnostics, "network.collection.required", file, $"servers[{index}].ports", "The port collection is required.");
                hasUnsafeStructure = true;
            }
        }

        for (var index = 0; index < network.Connections.Count; index++)
        {
            var connection = network.Connections[index];
            if (connection is null)
            {
                Add(diagnostics, "network.definition.required", file, $"connections[{index}]", "A connection definition is required.");
                hasUnsafeStructure = true;
            }
            else if (connection.From is null || connection.To is null)
            {
                Add(diagnostics, "network.connection.endpoint.required", file, $"connections[{index}]", "Both connection endpoints are required.");
                hasUnsafeStructure = true;
            }
        }

        if (hasUnsafeStructure)
            return;

        foreach (var error in networkValidator.Validate(network))
            Add(diagnostics, error.Code, file, error.Path, error.Message);
    }

    private static void Add(
        ICollection<ContentLoadDiagnostic> diagnostics,
        string code,
        string file,
        string path,
        string message) =>
        diagnostics.Add(new ContentLoadDiagnostic(code, file, path, message));
}
