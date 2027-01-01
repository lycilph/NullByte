using NullByte.Core.Gameplay;
using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;
using System.IO;

namespace NullByte.Presentation.ContentEditor;

/// <summary>
/// Loads the manifest and manifest-referenced files into lossless documents and
/// validates their serialized state through the normal Core content boundary.
/// </summary>
public sealed class ContentPackWorkspace
{
    private const string ManifestFileName = "manifest.json";

    private readonly List<ContentDocument> documents = [];
    private readonly List<ContentDiagnostic> loadDiagnostics = [];
    private readonly List<ContentDiagnostic> validationDiagnostics = [];
    private readonly Dictionary<string, ContentDocument> sectionDocuments = new(StringComparer.Ordinal);

    private ContentPackWorkspace(string rootPath)
    {
        RootPath = rootPath;
    }

    public string RootPath { get; }

    public ContentDocument? Manifest { get; private set; }

    public IReadOnlyList<ContentDocument> Documents => documents;

    public IReadOnlyList<ContentDiagnostic> Diagnostics => [.. loadDiagnostics, .. validationDiagnostics];

    public IReadOnlyList<string> DirtyDocumentPaths =>
        documents.Where(document => document.IsDirty).Select(document => document.RelativePath).ToArray();

    public int DirtyDocumentCount => documents.Count(document => document.IsDirty);

    public bool HasUnsavedChanges => documents.Any(document => document.IsDirty);

    public GameSetup? ValidatedSetup { get; private set; }

    public static ContentPackWorkspace Load(string contentDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentDirectory);
        var root = Path.GetFullPath(contentDirectory);
        return ContentRootTransaction.Read(root, () =>
        {
            var workspace = new ContentPackWorkspace(root);
            workspace.LoadCore();
            return workspace;
        });
    }

    public ContentDocument? FindDocumentBySection(string sectionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionKey);
        return sectionDocuments.GetValueOrDefault(sectionKey);
    }

    public ContentDocument? FindDocument(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        var normalized = NormalizeRelativePath(relativePath);
        return documents.FirstOrDefault(document =>
            string.Equals(document.RelativePath, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<ContentDiagnostic> Validate()
    {
        validationDiagnostics.Clear();
        ValidatedSetup = null;

        if (loadDiagnostics.Count > 0)
            return Diagnostics;

        var schemaErrors = false;
        foreach (var document in documents)
        {
            var sectionKey = ContentJsonSchemaCatalog.GetSectionKeyForDocument(
                document.RelativePath,
                document.SectionKey);
            var schema = ContentJsonSchemaCatalog.GetSchema(sectionKey);
            if (schema is null)
                continue;

            var schemaDiagnostics = ContentJsonSchemaValidator.Validate(
                document.Json,
                schema,
                document.RelativePath);
            foreach (var diagnostic in schemaDiagnostics)
            {
                if (diagnostic.Severity == ContentDiagnosticSeverity.Error)
                    schemaErrors = true;
                validationDiagnostics.Add(ContentDiagnosticEnricher.Enrich(
                    diagnostic,
                    document,
                    sectionKey));
            }
        }

        if (schemaErrors)
            return Diagnostics;

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var document in documents)
            files.TryAdd(document.RelativePath, document.Serialize());

        var loadResult = new ContentLoader().LoadDocumentsForValidation(files);
        foreach (var issue in loadResult.Issues)
        {
            var document = issue.SourceFile is { Length: > 0 }
                ? FindDocument(issue.SourceFile)
                : null;
            if (document is null && issue.Section is { Length: > 0 })
                document = FindDocumentBySection(issue.Section);
            var severity = issue.Severity == ContentLoadIssueSeverity.Error
                ? ContentDiagnosticSeverity.Error
                : ContentDiagnosticSeverity.Warning;
            var diagnostic = new ContentDiagnostic(
                severity,
                issue.Code,
                issue.Message,
                issue.SourceFile ?? document?.RelativePath,
                DefinitionId: issue.DefinitionId,
                JsonPath: issue.JsonPath,
                Line: issue.Line,
                Column: issue.Column);
            validationDiagnostics.Add(document is null
                ? diagnostic
                : ContentDiagnosticEnricher.Enrich(diagnostic, document, document.SectionKey));
        }

        ValidatedSetup = loadResult.Setup;
        return Diagnostics;
    }

    public void MarkAllSaved()
    {
        foreach (var document in documents)
            document.MarkSaved();
    }

    public ContentPublishResult Publish()
    {
        Validate();
        var errors = validationDiagnostics
            .Where(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Error)
            .ToArray();
        if (errors.Length > 0 || loadDiagnostics.Count > 0)
        {
            throw new ContentPublishException(
                "The content pack contains validation errors and cannot be published.",
                errors.Length > 0 ? errors : Diagnostics);
        }

        var files = documents.ToDictionary(
            document => document.RelativePath,
            document => document.Serialize(),
            StringComparer.OrdinalIgnoreCase);
        var result = ContentPublishService.Publish(RootPath, files);
        MarkAllSaved();
        return result;
    }

    private void LoadCore()
    {
        if (!Directory.Exists(RootPath))
        {
            loadDiagnostics.Add(new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                "content.directory-missing",
                $"Content directory '{RootPath}' was not found."));
            return;
        }

        var manifestFullPath = Path.Combine(RootPath, ManifestFileName);
        if (!File.Exists(manifestFullPath))
        {
            loadDiagnostics.Add(new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                "content.manifest-missing",
                $"Content manifest '{manifestFullPath}' was not found.",
                SourceFile: ManifestFileName));
            return;
        }

        if (!TryReadText(manifestFullPath, ManifestFileName, out var manifestText))
            return;

        if (!TryParse(ManifestFileName, manifestText, out var manifestJson))
            return;

        Manifest = new ContentDocument(ManifestFileName, manifestJson, "manifest");
        documents.Add(Manifest);

        if (manifestJson.Root is ContentJsonObject manifestObject)
            LoadManifestSections(manifestObject);

        if (loadDiagnostics.Count == 0)
            Validate();
    }

    private void LoadManifestSections(ContentJsonObject manifest)
    {
        LoadManifestSectionProperties(manifest, string.Empty, string.Empty);
    }

    private void LoadManifestSectionProperties(
        ContentJsonObject container,
        string sectionPrefix,
        string manifestPathPrefix)
    {
        foreach (var property in container.Properties)
        {
            if (sectionPrefix.Length == 0 &&
                string.Equals(property.Name, "formatVersion", StringComparison.Ordinal))
            {
                continue;
            }

            var sectionKey = sectionPrefix.Length == 0
                ? property.Name
                : $"{sectionPrefix}.{property.Name}";
            var manifestPath = ContentJsonPath.Property(manifestPathPrefix, property.Name);
            if (property.Value is ContentJsonObject nested)
            {
                LoadManifestSectionProperties(nested, sectionKey, manifestPath);
                continue;
            }
            if (property.Value is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar)
                continue;

            var relativePath = scalar.StringValue ?? string.Empty;
            if (!TryResolveContentFile(relativePath, sectionKey, manifestPath, out var fullPath, out var normalizedRelative))
                continue;

            if (!File.Exists(fullPath))
            {
                loadDiagnostics.Add(new ContentDiagnostic(
                    ContentDiagnosticSeverity.Error,
                    "content.missing-file",
                    $"Content file '{relativePath}' for section '{sectionKey}' was not found.",
                    SourceFile: relativePath,
                    JsonPath: manifestPath));
                continue;
            }

            if (!TryReadText(fullPath, normalizedRelative, out var sectionText))
                continue;

            if (!TryParse(normalizedRelative, sectionText, out var sectionJson))
                continue;

            var document = new ContentDocument(normalizedRelative, sectionJson, sectionKey);
            sectionDocuments[sectionKey] = document;
            documents.Add(document);
        }
    }

    private bool TryReadText(string fullPath, string relativePath, out string text)
    {
        try
        {
            text = File.ReadAllText(fullPath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            loadDiagnostics.Add(new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                "content.read-failed",
                $"Invalid content file '{relativePath}': {exception.Message}",
                SourceFile: relativePath));
            text = string.Empty;
            return false;
        }
    }

    private bool TryParse(string relativePath, string text, out ContentJsonDocument document)
    {
        try
        {
            document = ContentJsonDocument.Parse(text);
            return true;
        }
        catch (ContentJsonParseException exception)
        {
            loadDiagnostics.Add(new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                "content.parse",
                exception.Message,
                SourceFile: relativePath,
                JsonPath: exception.JsonPath,
                Line: exception.Line,
                Column: exception.Column));
            document = null!;
            return false;
        }
    }

    private bool TryResolveContentFile(
        string relativePath,
        string section,
        string manifestPath,
        out string fullPath,
        out string normalizedRelative)
    {
        fullPath = string.Empty;
        normalizedRelative = string.Empty;

        if (string.IsNullOrWhiteSpace(relativePath))
            return AddManifestPathDiagnostic(manifestPath, $"Manifest section '{section}' requires a relative file path.");
        if (Path.IsPathRooted(relativePath))
            return AddManifestPathDiagnostic(manifestPath, $"Manifest section '{section}' path '{relativePath}' must be relative.");

        var candidate = Path.GetFullPath(Path.Combine(RootPath, relativePath));
        var relative = Path.GetRelativePath(RootPath, candidate);
        if (relative == "." ||
            relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.IsPathRooted(relative))
        {
            return AddManifestPathDiagnostic(
                manifestPath,
                $"Manifest section '{section}' path '{relativePath}' escapes the content directory.");
        }

        fullPath = candidate;
        normalizedRelative = NormalizeRelativePath(relative);
        return true;
    }

    private bool AddManifestPathDiagnostic(string manifestPath, string message)
    {
        loadDiagnostics.Add(new ContentDiagnostic(
            ContentDiagnosticSeverity.Error,
            "content.manifest-path",
            message,
            SourceFile: ManifestFileName,
            JsonPath: manifestPath));
        return false;
    }

    private static string NormalizeRelativePath(string path) => path.Replace('\\', '/');
}
