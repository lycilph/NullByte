using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;
using System.Text.Json;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ProgressionCatalogProviderTests
{
    [Fact]
    public void Load_AuthoredContent_MapsEightFactionsAndTwentyFiveAugmentations()
    {
        var catalog = new ProgressionCatalogProvider().Load();

        Assert.Equal(8, catalog.Factions.Count);
        Assert.Equal(25, catalog.Augmentations.Count);
        var ghostline = Assert.Single(catalog.Factions, faction => faction.Id == "ghostline");
        Assert.Contains("hacking", ghostline.WorkKinds);
        var testLab = Assert.Single(catalog.Factions, faction => faction.Id == "test-lab");
        Assert.Equal(3, testLab.WorkKinds.Count);
        Assert.Empty(testLab.Enemies);
        Assert.Contains("hacking", testLab.WorkKinds);
        Assert.Contains("field", testLab.WorkKinds);
        Assert.Contains("security", testLab.WorkKinds);
        var nightwatch = Assert.Single(catalog.Factions, faction => faction.Id == "nightwatch");
        Assert.Contains("redline", nightwatch.Enemies);
        var repeatable = Assert.Single(catalog.Augmentations, augmentation => augmentation.Id == "neuroflux-governor");
        Assert.True(repeatable.Repeatable);
        Assert.Equal(1.01, repeatable.Effects["hackingSkill"]);
        var testAugmentation = Assert.Single(catalog.Augmentations, augmentation => augmentation.Id == "test-augmentation");
        Assert.Contains("test-lab", testAugmentation.FactionIds);
        Assert.Equal(1000, testAugmentation.BasePrice);
        Assert.Equal(1, testAugmentation.BaseReputation);
        Assert.Equal(1.10, testAugmentation.Effects["hackingSkill"]);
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
