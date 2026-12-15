using NullByte.Content.Narrative;

namespace NullByte.Content.Tests;

public sealed class ImageCatalogValidatorTests
{
    private readonly ImageCatalogValidator validator = new();

    [Fact]
    public void Validate_EmptyCatalog_ReturnsNoErrors()
    {
        Assert.Empty(validator.Validate(new ImageCatalogContentDefinition()));
    }

    [Fact]
    public void Validate_ValidImage_ReturnsNoErrors()
    {
        var content = new ImageCatalogContentDefinition
        {
            Images =
            [
                new ImageDefinition
                {
                    Id = "system.hero",
                    Source = "images/system-hero.png",
                    AltText = "SYSTEM artwork."
                }
            ]
        };

        Assert.Empty(validator.Validate(content));
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("/rooted/image.png")]
    [InlineData("images\\outside.png")]
    public void Validate_UnsafeSource_ReturnsError(string source)
    {
        var content = new ImageCatalogContentDefinition
        {
            Images =
            [
                new ImageDefinition
                {
                    Id = "unsafe",
                    Source = source,
                    AltText = "Unsafe."
                }
            ]
        };

        Assert.Contains(
            validator.Validate(content),
            error => error.Code == "narrative.image.source.invalid");
    }

    [Fact]
    public void Validate_DuplicateIdsAndSources_ReturnsErrors()
    {
        var image = new ImageDefinition
        {
            Id = "same",
            Source = "images/same.png",
            AltText = "Image."
        };
        var errors = validator.Validate(new ImageCatalogContentDefinition { Images = [image, image] });

        Assert.Contains(errors, error => error.Code == "narrative.image.id.duplicate");
        Assert.Contains(errors, error => error.Code == "narrative.image.source.duplicate");
    }
}
