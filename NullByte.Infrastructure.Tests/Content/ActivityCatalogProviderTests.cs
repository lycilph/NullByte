using NullByte.Core.Persistence.Restoration;
using NullByte.Domain.Activities;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;
using System.Text.Json;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ActivityCatalogProviderTests
{
    [Fact]
    public void Load_AuthoredContent_MapsWorkStudyTrainingAndCrimeWithoutFactionContent()
    {
        var catalog = new ActivityCatalogProvider().Load();

        Assert.Equal(8, catalog.Courses.Length);
        Assert.Equal(4, catalog.Facilities.Length);
        Assert.Equal(3, catalog.Companies.Length);
        Assert.Equal(6, catalog.Crimes.Length);
        Assert.Contains(catalog.Crimes, x => x.Id == "shoplift");
        Assert.DoesNotContain("Faction", typeof(ActivityKind).GetEnumNames());
    }

    [Fact]
    public async Task Load_ManifestReferencesActivityFile_UsesDeclaredFile()
    {
        using var directory = new TemporaryDirectory();
        var content = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Content", "activities.json"),
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("custom-activities.json"), content, TestContext.Current.CancellationToken);
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "activities": "custom-activities.json" }
            """, TestContext.Current.CancellationToken);

        var catalog = new ActivityCatalogProvider(manifestPath).Load();

        Assert.Equal(8, catalog.Courses.Length);
    }

    [Fact]
    public async Task Load_MissingActivitiesEntry_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.default", "contentVersion": "1.0.0" }
            """, TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() => new ActivityCatalogProvider(manifestPath).Load());

        Assert.Contains("activities", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_InvalidReferencedActivityFile_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "activities": "activities.json" }
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("activities.json"), "{ not valid json", TestContext.Current.CancellationToken);

        Assert.Throws<JsonException>(() => new ActivityCatalogProvider(manifestPath).Load());
    }

    [Fact]
    public async Task Load_InvalidAuthoredContent_ThrowsWithValidationDetails()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("activities.json");
        await File.WriteAllTextAsync(path, """
            { "courses": [], "facilities": [], "companies": [], "crimes": [] }
            """, TestContext.Current.CancellationToken);
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "activities": "activities.json" }
            """, TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() => new ActivityCatalogProvider(manifestPath).Load());

        Assert.Contains("courses", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("facilities", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Restore_AuthoredCatalogCrimeAndCompanyActivity_RecognizesAuthoredDefinitions()
    {
        var snapshot = new GameSaveSnapshot(DateTimeOffset.UnixEpoch, 0, TimeSpan.Zero, TimeSpan.Zero, 0, 1, [], [], "nullbyte.default", "1.0.0")
        {
            Activity = new GameSaveActivitySnapshot("Crime", "deal-drugs", null, null, null, 0, true, "Focused", 10, TimeSpan.FromSeconds(4).Ticks, 4, 0, 0, 0, 0),
            CompanyReputation = System.Collections.Immutable.ImmutableDictionary<string, double>.Empty.Add("meridian-dynamics", 40),
            Employment = System.Collections.Immutable.ImmutableDictionary<string, GameSaveEmploymentSnapshot>.Empty.Add("meridian-dynamics", new("software", 0))
        };

        var state = new GameSaveRestorer([], new ActivityCatalogProvider()).Restore(snapshot, "nullbyte.default", "1.0.0").State;

        Assert.Equal("deal-drugs", state.Activities.Current!.DefinitionId);
        Assert.Equal(ActivityMode.Background, state.Activities.Current.Mode);
        Assert.Equal(40, state.Employment.GetReputation("meridian-dynamics"));
    }
}
