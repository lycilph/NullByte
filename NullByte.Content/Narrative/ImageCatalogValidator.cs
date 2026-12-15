namespace NullByte.Content.Narrative;

/// <summary>Validates image metadata without coupling authored dialogue to physical asset paths.</summary>
public sealed class ImageCatalogValidator
{
    public IReadOnlyList<NarrativeContentValidationError> Validate(ImageCatalogContentDefinition content)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<NarrativeContentValidationError> errors = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<string> sources = new(StringComparer.Ordinal);

        if (content.Images is null)
        {
            errors.Add(new("narrative.images.required", "images", "The image collection is required."));
            return errors;
        }

        for (var index = 0; index < content.Images.Count; index++)
        {
            var image = content.Images[index];
            var path = $"images[{index}]";

            if (image is null)
            {
                errors.Add(new("narrative.image.required", path, "An image definition is required."));
                continue;
            }

            AddRequired(image.Id, $"{path}.id", "Image identifier is required.");
            AddRequired(image.Source, $"{path}.source", "Image source is required.");
            AddRequired(image.AltText, $"{path}.altText", "Image alternative text is required.");

            if (!string.IsNullOrWhiteSpace(image.Id) && !ids.Add(image.Id))
            {
                errors.Add(new(
                    "narrative.image.id.duplicate",
                    $"{path}.id",
                    $"Image ID '{image.Id}' is duplicated."));
            }

            if (!string.IsNullOrWhiteSpace(image.Source))
            {
                if (!IsSafeRelativePath(image.Source))
                {
                    errors.Add(new(
                        "narrative.image.source.invalid",
                        $"{path}.source",
                        "Image source must be a normalized relative path within the content directory."));
                }
                else if (!sources.Add(image.Source))
                {
                    errors.Add(new(
                        "narrative.image.source.duplicate",
                        $"{path}.source",
                        $"Image source '{image.Source}' is already registered."));
                }
            }
        }

        return errors;

        void AddRequired(string? value, string errorPath, string message)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add(new("narrative.image.value.required", errorPath, message));
            }
        }
    }

    private static bool IsSafeRelativePath(string path)
    {
        if (Path.IsPathRooted(path) || path.Contains('\\') || path.Contains(':'))
        {
            return false;
        }

        return path.Split('/').All(segment =>
            segment.Length > 0 &&
            segment is not "." and not ".." &&
            !segment.Any(char.IsControl));
    }
}
