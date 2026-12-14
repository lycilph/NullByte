namespace NullByte.Content.Narrative;
public sealed class ImageCatalogValidator
{
    public IReadOnlyList<NarrativeContentValidationError> Validate(ImageCatalogContentDefinition content)
    {
        ArgumentNullException.ThrowIfNull(content);
        List<NarrativeContentValidationError> errors = [];
        HashSet<string> ids = new(StringComparer.Ordinal), sources = new(StringComparer.Ordinal);
        if (content.Images is null) { errors.Add(new("narrative.images.required", "images", "The image collection is required.")); return errors; }
        for (var i = 0; i < content.Images.Count; i++)
        {
            var image = content.Images[i]; var path = $"images[{i}]";
            if (image is null) { errors.Add(new("narrative.image.required", path, "An image definition is required.")); continue; }
            Required(image.Id, $"{path}.id", "Image identifier is required.");
            Required(image.Source, $"{path}.source", "Image source is required.");
            Required(image.AltText, $"{path}.altText", "Image alternative text is required.");
            if (!string.IsNullOrWhiteSpace(image.Id) && !ids.Add(image.Id)) errors.Add(new("narrative.image.id.duplicate", $"{path}.id", $"Image ID '{image.Id}' is duplicated."));
            if (!string.IsNullOrWhiteSpace(image.Source))
            {
                if (!SafePath(image.Source)) errors.Add(new("narrative.image.source.invalid", $"{path}.source", "Image source must be a normalized relative path within the content directory."));
                else if (!sources.Add(image.Source)) errors.Add(new("narrative.image.source.duplicate", $"{path}.source", $"Image source '{image.Source}' is already registered."));
            }
        }
        return errors;
        void Required(string? value, string path, string message) { if (string.IsNullOrWhiteSpace(value)) errors.Add(new("narrative.image.value.required", path, message)); }
    }
    private static bool SafePath(string path) => !Path.IsPathRooted(path) && !path.Contains('\\') && !path.Contains(':') && path.Split('/').All(s => s.Length > 0 && s is not "." and not ".." && !s.Any(char.IsControl));
}
