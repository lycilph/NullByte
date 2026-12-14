namespace NullByte.Content.Narrative;
public sealed record ImageCatalogContentDefinition { public IReadOnlyList<ImageDefinition?>? Images { get; init; } = []; }
public sealed record ImageDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string AltText { get; init; } = string.Empty;
}
