namespace NullByte.Content.Narrative;

/// <summary>Root of authored presentation image metadata, kept separate from dialogue text.</summary>
public sealed record ImageCatalogContentDefinition
{
    public IReadOnlyList<ImageDefinition?>? Images { get; init; } = [];
}

/// <summary>A stable image identifier and a content-relative asset path.</summary>
public sealed record ImageDefinition
{
    public string Id { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public string AltText { get; init; } = string.Empty;
}
