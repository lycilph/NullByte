namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>Registrations for the manifest-backed content types in the current pack.</summary>
public static class ContentTypeCatalog
{
    private static readonly ContentTypeRegistration[] DefaultTypes =
    [
        Collection("narrative.entries", "Narrative entries", "narrative.entries", "/entries", "id", null,
            [new("ID", "id")]),
        Collection("narrative.discoveries", "Discoveries", "narrative.discoveries", "/discoveries", "id", null,
            [new("ID", "id"), new("Hostname", "hostname"), new("Path", "path")]),
        Collection("narrative.dialogues", "Dialogues", "narrative.dialogues", "/dialogues", "id", "title",
            [new("ID", "id"), new("Title", "title"), new("Kind", "kind")],
            viewArchetype: ContentViewArchetype.Graph),
        Collection("narrative.unlocks", "Unlocks", "narrative.unlocks", "/unlocks", "id", "name",
            [new("ID", "id"), new("Name", "name"), new("Initially available", "initiallyAvailable")]),
        Collection("narrative.journalGuideEntries", "Journal guide entries", "narrative.journalGuideEntries", "/journalGuideEntries", "id", "title",
            [new("ID", "id"), new("Title", "title")]),
        Collection("activities.facilities", "Facilities", "activities.facilities", "/facilities", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.courses", "Courses", "activities.courses", "/courses", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.companies", "Companies", "activities.companies", "/companies", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.crimes", "Crimes", "activities.crimes", "/crimes", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("factions.factions", "Factions", "factions", "/factions", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("augmentations.augmentations", "Augmentations", "augmentations", "/augmentations", "id", "name",
            [new("ID", "id"), new("Name", "name")],
            viewArchetype: ContentViewArchetype.Graph),
        Collection("hardware.hardware", "Hardware", "hardware", "/hardware", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("network.servers", "Servers", "network.servers", "/servers", "id", "hostname",
            [new("ID", "id"), new("Hostname", "hostname"), new("RAM", "ramGb")],
            viewArchetype: ContentViewArchetype.Graph),
        Collection("programs.programs", "Programs", "programs", "/programs", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("eventRules.rules", "Event rules", "eventRules", "/rules", "id", null,
            [new("ID", "id"), new("Milestone", "milestone"), new("Lifetime", "lifetime")],
            ContentSpecializedEditor.EventRule),
        new ContentTypeRegistration(
            "balance.balance",
            "Balance",
            "balance",
            string.Empty,
            ContentTypeMultiplicity.Single,
            viewArchetype: ContentViewArchetype.Table)
    ];

    public static IReadOnlyList<ContentTypeRegistration> CreateDefault() => DefaultTypes;

    private static ContentTypeRegistration Collection(
        string identifier,
        string displayName,
        string manifestSection,
        string jsonPath,
        string identityProperty,
        string? titleProperty,
        IReadOnlyList<ContentOverviewColumn> columns,
        ContentSpecializedEditor specializedEditor = ContentSpecializedEditor.None,
        ContentViewArchetype viewArchetype = ContentViewArchetype.ListForm) =>
        new(
            identifier,
            displayName,
            manifestSection,
            jsonPath,
            ContentTypeMultiplicity.Collection,
            identityProperty,
            titleProperty,
            columns,
            specializedEditor,
            viewArchetype);
}
