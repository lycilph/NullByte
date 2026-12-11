using System.Text.Json;
using NullByte.Domain.Progression;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ProgressionCatalogProviderTests
{
    [Fact]
    public void Load_AuthoredLegacyContent_MapsSevenFactionsAndTwentyFourAugmentations()
    {
        var catalog = new ProgressionCatalogProvider().Load();

        Assert.Equal(7, catalog.Factions.Factions.Count);
        Assert.Equal(24, catalog.Augmentations.Augmentations.Count);
        Assert.True(catalog.Factions.TryGet("ghostline", out var ghostline));
        Assert.Contains(FactionWorkKind.Hacking, ghostline!.WorkKinds);
        Assert.True(catalog.Factions.TryGet("nightwatch", out var nightwatch));
        Assert.Contains("redline", nightwatch!.Enemies);
        Assert.True(catalog.Augmentations.TryGet("neuroflux-governor", out var repeatable));
        Assert.True(repeatable!.Repeatable);
        Assert.Equal(1.01, repeatable.Effects[AugmentationModifier.HackingSkill]);
    }

    [Fact]
    public async Task Load_InvalidJson_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("factions.json"), "{ invalid", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("augmentations.json"), "{ }", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("manifest.json"), """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "factions": "factions.json", "augmentations": "augmentations.json" }
            """, TestContext.Current.CancellationToken);

        Assert.Throws<JsonException>(() => new ProgressionCatalogProvider(directory.GetFilePath("manifest.json")).Load());
    }

    [Fact]
    public async Task Load_UnknownAugmentationPrerequisite_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("factions.json"), """
            { "factions": [ { "name": "test", "description": "test faction", "work": ["hacking"] } ] }
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("augmentations.json"), """
            { "augmentations": [ { "name": "test-augmentation", "description": "test", "factions": ["test"], "basePrice": 1, "baseReputation": 1, "prerequisites": ["missing"], "effects": { "hackingSkill": 1.1 } } ] }
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("manifest.json"), """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "factions": "factions.json", "augmentations": "augmentations.json" }
            """, TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() =>
            new ProgressionCatalogProvider(directory.GetFilePath("manifest.json")).Load());

        Assert.Contains("unknown prerequisite", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
