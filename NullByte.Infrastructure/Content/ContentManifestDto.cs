namespace NullByte.Infrastructure.Content;

internal sealed class ContentManifestDto
{
    public int FormatVersion { get; init; }
    public string? Network { get; init; }
    public string? Progression { get; init; }
}
