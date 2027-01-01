namespace NullByte.Presentation.ContentEditor;

public enum ContentTypeMultiplicity
{
    Collection,
    Single,
    Nested
}

public enum ContentSpecializedEditor
{
    None,
    EventRule
}

public enum ContentViewArchetype
{
    ListForm,
    Graph,
    Table
}

public sealed record ContentOverviewColumn(string Header, string Property);

/// <summary>
/// Describes one editable content type or section within a manifest-referenced content file.
/// </summary>
public sealed record ContentTypeRegistration
{
    public ContentTypeRegistration(
        string identifier,
        string displayName,
        string manifestSection,
        string jsonPath,
        ContentTypeMultiplicity multiplicity,
        string? identityProperty = null,
        string? titleProperty = null,
        IReadOnlyList<ContentOverviewColumn>? overviewColumns = null,
        ContentSpecializedEditor specializedEditor = ContentSpecializedEditor.None,
        ContentViewArchetype viewArchetype = ContentViewArchetype.ListForm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestSection);
        ArgumentNullException.ThrowIfNull(jsonPath);

        if (jsonPath.Length > 0 && !jsonPath.StartsWith('/'))
            throw new ArgumentException("JSON paths must be empty for the document root or start with '/'.", nameof(jsonPath));

        if (multiplicity == ContentTypeMultiplicity.Collection && string.IsNullOrWhiteSpace(identityProperty))
            throw new ArgumentException("Collection content types require an identity property.", nameof(identityProperty));

        if (identityProperty is not null && string.IsNullOrWhiteSpace(identityProperty))
            throw new ArgumentException("Identity property cannot be blank.", nameof(identityProperty));
        if (titleProperty is not null && string.IsNullOrWhiteSpace(titleProperty))
            throw new ArgumentException("Title property cannot be blank.", nameof(titleProperty));

        Identifier = identifier;
        DisplayName = displayName;
        ManifestSection = manifestSection;
        JsonPath = jsonPath;
        Multiplicity = multiplicity;
        IdentityProperty = identityProperty;
        TitleProperty = titleProperty;
        OverviewColumns = overviewColumns?.ToArray() ?? [];
        SpecializedEditor = specializedEditor;
        ViewArchetype = viewArchetype;
    }

    public string Identifier { get; }

    public string DisplayName { get; }

    public string ManifestSection { get; }

    /// <summary>JSON Pointer from the manifest-referenced document root.</summary>
    public string JsonPath { get; }

    public ContentTypeMultiplicity Multiplicity { get; }

    public string? IdentityProperty { get; }

    public string? TitleProperty { get; }

    public IReadOnlyList<ContentOverviewColumn> OverviewColumns { get; }

    public ContentSpecializedEditor SpecializedEditor { get; }

    public ContentViewArchetype ViewArchetype { get; }
}
