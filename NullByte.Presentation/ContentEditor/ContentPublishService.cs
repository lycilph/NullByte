using NullByte.Presentation.Content;
using System.IO;
using System.Text;

namespace NullByte.Presentation.ContentEditor;

public sealed class ContentPublishException : Exception
{
    public ContentPublishException(
        string message,
        IReadOnlyList<ContentDiagnostic>? diagnostics = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Diagnostics = diagnostics ?? [];
    }

    public IReadOnlyList<ContentDiagnostic> Diagnostics { get; }
}

public sealed record ContentPublishResult(
    string ContentRoot,
    int DocumentCount,
    int PreservedFileCount);

/// <summary>
/// Publishes a complete content pack by writing a sibling staging directory,
/// validating it through the normal content loader and atomically swapping it
/// into the active content root while retaining the previous pack until activation.
/// </summary>
public static class ContentPublishService
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static ContentPublishResult Publish(
        string contentRoot,
        IReadOnlyDictionary<string, string> documents,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        ArgumentNullException.ThrowIfNull(documents);

        var root = ContentRootTransaction.NormalizeRoot(contentRoot);
        if (!Directory.Exists(root))
            throw new ContentPublishException($"Content directory '{root}' was not found.");

        var normalizedDocuments = NormalizeDocuments(root, documents);
        if (!normalizedDocuments.ContainsKey("manifest.json"))
            throw new ContentPublishException("Cannot publish a content pack without manifest.json.");

        ContentRootTransaction.Read(root, () => { });
        var stage = ContentRootTransaction.CreateStageDirectory(root);
        try
        {
            var preservedFiles = CopyActivePack(
                root,
                stage,
                normalizedDocuments.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase),
                cancellationToken);
            foreach (var (relativePath, text) in normalizedDocuments)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.Combine(stage, relativePath.Replace('/', Path.DirectorySeparatorChar));
                var parent = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);
                File.WriteAllText(target, text, Utf8NoBom);
            }

            var validation = new ContentLoader().LoadForValidation(stage);
            if (validation.HasErrors || validation.Setup is null)
            {
                var diagnostics = validation.Issues
                    .Where(issue => issue.Severity == ContentLoadIssueSeverity.Error)
                    .Select(issue => new ContentDiagnostic(
                        ContentDiagnosticSeverity.Error,
                        issue.Code,
                        issue.Message,
                        SourceFile: issue.SourceFile,
                        DefinitionId: issue.DefinitionId,
                        JsonPath: issue.JsonPath,
                        Line: issue.Line,
                        Column: issue.Column))
                    .ToArray();
                var first = validation.Issues.FirstOrDefault(issue =>
                    issue.Severity == ContentLoadIssueSeverity.Error);
                var message = first is null
                    ? "Content pack validation failed."
                    : $"Content pack validation failed: {first.Message}";
                throw new ContentPublishException(message, diagnostics);
            }

            Activate(root, stage);
            stage = null;
            return new ContentPublishResult(root, normalizedDocuments.Count, preservedFiles);
        }
        catch (ContentPublishException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ContentPublishException(
                $"Failed to publish content pack: {exception.Message}",
                innerException: exception);
        }
        finally
        {
            if (stage is not null)
                ContentRootTransaction.TryDeleteDirectory(stage);
        }
    }

    private static Dictionary<string, string> NormalizeDocuments(
        string root,
        IReadOnlyDictionary<string, string> documents)
    {
        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in documents)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(value);
            if (Path.IsPathRooted(key))
                throw new ContentPublishException($"Document path '{key}' must be relative.");

            var fullPath = Path.GetFullPath(Path.Combine(root, key));
            var relative = Path.GetRelativePath(root, fullPath);
            if (relative == "." ||
                relative == ".." ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                Path.IsPathRooted(relative))
            {
                throw new ContentPublishException($"Document path '{key}' escapes the content directory.");
            }

            var normalizedKey = relative.Replace('\\', '/');
            if (!normalized.TryAdd(normalizedKey, value))
                throw new ContentPublishException($"Duplicate document path '{normalizedKey}'.");
        }
        return normalized;
    }

    private static int CopyActivePack(
        string root,
        string stage,
        IReadOnlySet<string> replacedDocuments,
        CancellationToken cancellationToken)
    {
        var preserved = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (replacedDocuments.Contains(relative))
                continue;

            var target = Path.Combine(stage, relative.Replace('/', Path.DirectorySeparatorChar));
            var parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            File.Copy(file, target, overwrite: true);
            preserved++;
        }
        return preserved;
    }

    private static void Activate(string root, string stage)
    {
        using var lease = ContentRootTransaction.Acquire(root);
        ContentRootTransaction.RecoverLocked(root, cleanStages: false);
        var previous = ContentRootTransaction.PreviousPath(root);
        if (Directory.Exists(previous))
            ContentRootTransaction.TryDeleteDirectory(previous);

        MoveDirectoryWithRetry(root, previous);
        try
        {
            MoveDirectoryWithRetry(stage, root);
        }
        catch
        {
            if (!Directory.Exists(root) && Directory.Exists(previous))
            {
                try
                {
                    MoveDirectoryWithRetry(previous, root);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            throw;
        }

        ContentRootTransaction.TryDeleteDirectory(previous);
    }

    private static void MoveDirectoryWithRetry(string source, string destination)
    {
        const int attempts = 5;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception exception) when (
                attempt < attempts - 1 &&
                exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(25 * (attempt + 1));
            }
        }
    }
}
