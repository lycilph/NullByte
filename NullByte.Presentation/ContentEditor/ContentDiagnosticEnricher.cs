using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor;

/// <summary>
/// Resolves source locations, owning definitions and content type identifiers for
/// diagnostics produced without direct knowledge of the lossless JSON document.
/// </summary>
public static class ContentDiagnosticEnricher
{
    private static readonly Dictionary<(string Section, string Property), string> ContentTypeIdentifiers = new()
    {
        [("narrative", "entries")] = "narrative.entries",
        [("narrative", "discoveries")] = "narrative.discoveries",
        [("narrative", "dialogues")] = "narrative.dialogues",
        [("narrative", "unlocks")] = "narrative.unlocks",
        [("narrative", "journalGuideEntries")] = "narrative.journalGuideEntries",
        [("activities", "facilities")] = "activities.facilities",
        [("activities", "courses")] = "activities.courses",
        [("activities", "companies")] = "activities.companies",
        [("activities", "crimes")] = "activities.crimes",
        [("factions", "factions")] = "factions.factions",
        [("augmentations", "augmentations")] = "augmentations.augmentations",
        [("hardware", "hardware")] = "hardware.hardware",
        [("network", "servers")] = "network.servers",
        [("programs", "programs")] = "programs.programs",
        [("eventRules", "rules")] = "eventRules.rules"
    };

    public static ContentDiagnostic Enrich(
        ContentDiagnostic diagnostic,
        ContentDocument document,
        string? sectionKey)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        ArgumentNullException.ThrowIfNull(document);

        var effectiveSection = sectionKey ?? document.SectionKey;
        var jsonPath = diagnostic.JsonPath;
        var definitionId = diagnostic.DefinitionId;
        if (string.IsNullOrWhiteSpace(definitionId) && !string.IsNullOrWhiteSpace(jsonPath))
            definitionId = TryReadDefinitionId(document.Root, jsonPath!);

        int? line = diagnostic.Line;
        int? column = diagnostic.Column;
        if (line is null && !string.IsNullOrWhiteSpace(jsonPath))
        {
            var location = Locate(document.Root, jsonPath!);
            line = location.Line;
            column = location.Column;
        }

        var contentTypeId = diagnostic.ContentTypeId ?? InferContentType(effectiveSection, jsonPath);
        return diagnostic with
        {
            SourceFile = diagnostic.SourceFile ?? document.RelativePath,
            ContentTypeId = contentTypeId,
            DefinitionId = definitionId,
            JsonPath = jsonPath,
            Line = line,
            Column = column
        };
    }

    private static string? InferContentType(string? sectionKey, string? jsonPath)
    {
        if (string.IsNullOrWhiteSpace(sectionKey))
            return null;
        if (string.Equals(sectionKey, "balance", StringComparison.OrdinalIgnoreCase))
            return "balance.balance";
        if (string.IsNullOrWhiteSpace(jsonPath))
            return null;

        var tokens = SplitPath(jsonPath);
        if (tokens.Count == 0)
            return null;
        return ContentTypeIdentifiers.GetValueOrDefault((sectionKey.ToLowerInvariant() switch
        {
            "eventrules" => "eventRules",
            _ => sectionKey
        }, tokens[0]));
    }

    private static string? TryReadDefinitionId(ContentJsonNode root, string jsonPath)
    {
        var tokens = SplitPath(jsonPath);
        if (tokens.Count < 2)
            return null;
        if (!int.TryParse(tokens[1], out _))
            return null;
        var prefix = "/" + Escape(tokens[0]) + "/" + tokens[1];
        if (!ContentJsonPath.TryResolve(root, prefix, out var node) ||
            node is not ContentJsonObject obj)
        {
            return null;
        }

        return obj.Get("id") is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar &&
               !string.IsNullOrWhiteSpace(scalar.StringValue)
            ? scalar.StringValue
            : null;
    }

    private static (int? Line, int? Column) Locate(ContentJsonNode root, string jsonPath)
    {
        if (ContentJsonPath.TryResolve(root, jsonPath, out var resolved) &&
            resolved is not null &&
            resolved.Line > 0)
        {
            return Normalize(resolved.Line, resolved.Column);
        }

        var tokens = SplitPath(jsonPath);
        ContentJsonNode? current = root;
        int? line = null;
        int? column = null;
        foreach (var token in tokens)
        {
            if (current is ContentJsonObject obj)
            {
                var property = obj.FindProperty(token);
                if (property is null)
                {
                    return line is not null ? (line, column) : Normalize(obj.Line, obj.Column);
                }
                if (property.Line > 0)
                {
                    line = property.Line;
                    column = property.Column;
                }
                current = property.Value;
            }
            else if (current is ContentJsonArray array)
            {
                if (!int.TryParse(token, out var index) || index < 0 || index >= array.Items.Count)
                {
                    return line is not null ? (line, column) : Normalize(array.Line, array.Column);
                }
                current = array.Items[index].Value;
                if (current.Line > 0)
                {
                    line = current.Line;
                    column = current.Column;
                }
            }
            else
            {
                break;
            }
        }

        return line is not null ? (line, column) : Normalize(current?.Line ?? 0, current?.Column ?? 0);
    }

    private static (int? Line, int? Column) Normalize(int line, int column) =>
        line > 0 ? (line, column > 0 ? column : null) : (null, null);

    private static List<string> SplitPath(string path)
    {
        var tokens = new List<string>();
        if (string.IsNullOrEmpty(path) || path[0] != '/')
            return tokens;
        foreach (var raw in path[1..].Split('/'))
        {
            if (raw.Length == 0)
                continue;
            tokens.Add(raw.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal));
        }
        return tokens;
    }

    private static string Escape(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
}
