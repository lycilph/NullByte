namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>Registrations for the manifest-backed content types in the current pack.</summary>
public static class ContentTypeCatalog
{
    private static readonly ContentTypeRegistration[] DefaultTypes =
    [
        Collection("narrative.entries", "Narrative entries", "narrative", "/entries", "id", null,
            [new("ID", "id")]),
        Collection("narrative.discoveries", "Discoveries", "narrative", "/discoveries", "id", null,
            [new("ID", "id"), new("Hostname", "hostname"), new("Path", "path")]),
        Collection("narrative.dialogues", "Dialogues", "narrative", "/dialogues", "id", "title",
            [new("ID", "id"), new("Title", "title"), new("Kind", "kind")]),
        Collection("narrative.unlocks", "Unlocks", "narrative", "/unlocks", "id", "name",
            [new("ID", "id"), new("Name", "name"), new("Initially available", "initiallyAvailable")]),
        Collection("narrative.journalGuideEntries", "Journal guide entries", "narrative", "/journalGuideEntries", "id", "title",
            [new("ID", "id"), new("Title", "title")]),
        Collection("activities.facilities", "Facilities", "activities", "/facilities", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.courses", "Courses", "activities", "/courses", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.companies", "Companies", "activities", "/companies", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("activities.crimes", "Crimes", "activities", "/crimes", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("factions.factions", "Factions", "factions", "/factions", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("augmentations.augmentations", "Augmentations", "augmentations", "/augmentations", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("hardware.hardware", "Hardware", "hardware", "/hardware", "id", "name",
            [new("ID", "id"), new("Name", "name")]),
        Collection("network.servers", "Servers", "network", "/servers", "id", "hostname",
            [new("ID", "id"), new("Hostname", "hostname"), new("RAM", "ramGb")]),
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
            ContentTypeMultiplicity.Single)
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
        ContentSpecializedEditor specializedEditor = ContentSpecializedEditor.None) =>
        new(
            identifier,
            displayName,
            manifestSection,
            jsonPath,
            ContentTypeMultiplicity.Collection,
            identityProperty,
            titleProperty,
            columns,
            specializedEditor);
}
