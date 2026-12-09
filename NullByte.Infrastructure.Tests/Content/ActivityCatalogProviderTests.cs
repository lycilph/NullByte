using NullByte.Domain.Activities;
using NullByte.Infrastructure.Content;
using NullByte.Core.Persistence.Model;
using NullByte.Core.Persistence.Restoration;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ActivityCatalogProviderTests
{
    [Fact]
    public void Load_LegacyActivityDefinitions_MapsWorkStudyTrainingAndCrimeWithoutFactionContent()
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
    public void Restore_LegacyCatalogCrimeAndCompanyActivity_RecognizesAuthoredDefinitions()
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
