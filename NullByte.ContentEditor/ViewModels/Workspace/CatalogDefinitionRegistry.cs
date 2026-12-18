namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>Describes the type-specific presentation of a content catalog.</summary>
public sealed record CatalogDefinition(
    string Category,
    string Group,
    string Subtitle,
    IReadOnlyList<CatalogColumnDefinition> Columns,
    IReadOnlyList<CatalogFilterDefinition> Filters,
    IReadOnlyList<CatalogSortDefinition> Sorts,
    IReadOnlyList<CatalogDetailSectionDefinition> DetailSections);

/// <summary>Defines one column in a catalog overview.</summary>
public sealed record CatalogColumnDefinition(string Header, string BindingPath, double Width = 1);

/// <summary>Defines a filter available in a catalog overview.</summary>
public sealed record CatalogFilterDefinition(string Id, string Label);

/// <summary>Defines a sort option available in a catalog overview.</summary>
public sealed record CatalogSortDefinition(string Id, string Label);

/// <summary>Defines a logical section in a type-specific detail panel.</summary>
public sealed record CatalogDetailSectionDefinition(string Id, string Title);

/// <summary>
/// Central registry for the ten editable v1 catalogs. Catalog-specific presentation
/// metadata lives here; content definitions and validation remain owned by NullByte.Content.
/// </summary>
public static class CatalogDefinitionRegistry
{
    private static readonly IReadOnlyList<CatalogFilterDefinition> CommonFilters =
    [
        new("All", "All items"),
        new("Drafts", "Drafts"),
        new("Invalid", "Invalid")
    ];

    private static readonly IReadOnlyList<CatalogSortDefinition> CommonSorts =
    [
        new("Id", "ID"),
        new("Primary", "Primary"),
        new("Secondary", "Secondary")
    ];

    public static IReadOnlyList<CatalogDefinition> All { get; } =
    [
        new(
            "Servers",
            "Network",
            "network.json",
            [
                new("HOSTNAME", nameof(CatalogRow.Id), 1.4),
                new("MAX MONEY", nameof(CatalogRow.Money), 0.9),
                new("DIFFICULTY", nameof(CatalogRow.Difficulty), 0.8),
                new("HACKING LEVEL", nameof(CatalogRow.Level), 0.9),
                new("RAM", nameof(CatalogRow.Ram), 0.7),
                new("PORTS", nameof(CatalogRow.Ports), 1.2),
                new("CONNECTIONS", nameof(CatalogRow.Connections), 1.2),
                new("STATE", nameof(CatalogRow.State), 0.9),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.4)
            ],
            [
                new("All", "All servers"),
                new("Home server", "Home server"),
                new("With ports", "With ports"),
                new("Without ports", "Without ports"),
                new("Connected", "Connected"),
                new("Orphaned", "Orphaned"),
                new("Drafts", "Drafts"),
                new("Invalid", "Invalid")
            ],
            [
                new("Hostname", "Hostname"),
                new("Money", "Maximum money"),
                new("Difficulty", "Difficulty"),
                new("Hacking level", "Hacking level"),
                new("RAM", "RAM")
            ],
            [
                new("identity", "Identity"),
                new("network", "Network configuration"),
                new("security", "Security"),
                new("economy", "Economy and resources"),
                new("connections", "Connections"),
                new("references", "Referenced by")
            ]),
        new(
            "Connections",
            "Network",
            "network.json",
            [
                new("FROM", nameof(CatalogRow.Primary), 1.2),
                new("TO", nameof(CatalogRow.Secondary), 1.2),
                new("CONNECTION", nameof(CatalogRow.Connections), 1.4),
                new("STATE", nameof(CatalogRow.State), 0.9),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.4)
            ],
            [
                new("All", "All connections"),
                new("Drafts", "Drafts"),
                new("Invalid", "Invalid")
            ],
            [
                new("From", "From server"),
                new("To", "To server")
            ],
            [
                new("endpoints", "Endpoints"),
                new("relationships", "Network relationships"),
                new("references", "Referenced by")
            ]),
        new(
            "Capabilities",
            "Progression",
            "progression.json",
            [
                new("ID", nameof(CatalogRow.Id), 1.2),
                new("NAME", nameof(CatalogRow.Primary), 1.3),
                new("DESCRIPTION", nameof(CatalogRow.Secondary), 1.8),
                new("REFERENCES", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("description", "Description"),
                new("grants", "Granted by"),
                new("references", "Referenced by")
            ]),
        new(
            "Programs",
            "Progression",
            "progression.json",
            [
                new("ID", nameof(CatalogRow.Id), 1.1),
                new("NAME", nameof(CatalogRow.Primary), 1.2),
                new("COST / SUMMARY", nameof(CatalogRow.Secondary), 1.4),
                new("RELATIONSHIPS", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("cost", "Cost and requirements"),
                new("effects", "Effects"),
                new("references", "Relationships")
            ]),
        new(
            "Systems",
            "Progression",
            "progression.json",
            [
                new("ID", nameof(CatalogRow.Id), 1.2),
                new("NAME", nameof(CatalogRow.Primary), 1.3),
                new("PROGRAMS", nameof(CatalogRow.Secondary), 1.5),
                new("CAPABILITIES", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("programs", "Programs"),
                new("capabilities", "Capabilities"),
                new("references", "Relationships")
            ]),
        new(
            "Milestones",
            "Progression",
            "progression.json",
            [
                new("ID", nameof(CatalogRow.Id), 1.4),
                new("TRIGGER", nameof(CatalogRow.Primary), 1.2),
                new("CONDITION", nameof(CatalogRow.Secondary), 1.8),
                new("GRANTS", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("trigger", "Trigger"),
                new("conditions", "Conditions"),
                new("grants", "Granted capabilities"),
                new("references", "Relationships")
            ]),
        new(
            "Events",
            "Narrative",
            "narrative/events",
            [
                new("ID", nameof(CatalogRow.Id), 1.4),
                new("TRIGGER FACT", nameof(CatalogRow.Primary), 1.3),
                new("FILTERS", nameof(CatalogRow.Secondary), 1.8),
                new("OUTCOME", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("trigger", "Trigger fact"),
                new("filters", "Fact filters"),
                new("outcome", "Outcome"),
                new("references", "Relationships")
            ]),
        new(
            "Discoveries",
            "Narrative",
            "narrative/discoveries",
            [
                new("ID", nameof(CatalogRow.Id), 1.2),
                new("TITLE", nameof(CatalogRow.Primary), 1.2),
                new("PREREQUISITES", nameof(CatalogRow.Secondary), 1.6),
                new("NARRATIVE LINKS", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("prerequisites", "Prerequisites"),
                new("narrative", "Narrative links"),
                new("references", "Relationships")
            ]),
        new(
            "Dialogue entries",
            "Narrative",
            "narrative/dialogue",
            [
                new("ID", nameof(CatalogRow.Id), 1.3),
                new("SPEAKER / TITLE", nameof(CatalogRow.Primary), 1.3),
                new("ACT / CATEGORY", nameof(CatalogRow.Secondary), 1.3),
                new("CHOICES / CONDITIONS", nameof(CatalogRow.References), 1.7),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("text", "Dialogue text"),
                new("choices", "Choices"),
                new("conditions", "Conditions"),
                new("metadata", "Metadata"),
                new("references", "Relationships")
            ]),
        new(
            "Images",
            "Narrative",
            "narrative/images",
            [
                new("ID", nameof(CatalogRow.Id), 1.2),
                new("ASSET", nameof(CatalogRow.Primary), 1.5),
                new("PRESENTATION", nameof(CatalogRow.Secondary), 1.5),
                new("USED BY", nameof(CatalogRow.References), 1.5),
                new("STATE", nameof(CatalogRow.State), 0.8),
                new("VALIDATION", nameof(CatalogRow.Validation), 1.3)
            ],
            CommonFilters,
            CommonSorts,
            [
                new("identity", "Identity"),
                new("asset", "Asset"),
                new("presentation", "Presentation"),
                new("references", "Used by")
            ])
    ];

    private static readonly IReadOnlyDictionary<string, CatalogDefinition> ByCategory =
        All.ToDictionary(definition => definition.Category, StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string category, out CatalogDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (ByCategory.TryGetValue(category, out var registeredDefinition))
        {
            definition = registeredDefinition;
            return true;
        }

        definition = null!;
        return false;
    }

    public static CatalogDefinition Get(string category) =>
        TryGet(category, out var definition)
            ? definition
            : throw new KeyNotFoundException($"No editable catalog is registered for '{category}'.");
}
