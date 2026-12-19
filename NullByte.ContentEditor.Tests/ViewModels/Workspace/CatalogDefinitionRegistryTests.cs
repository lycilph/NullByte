using NullByte.ContentEditor.ViewModels.Workspace;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class CatalogDefinitionRegistryTests
{
    [Fact]
    public void All_ContainsExactlyTheTenInScopeCatalogs()
    {
        Assert.Equal(
            new[] {
                "Servers",
                "Connections",
                "Capabilities",
                "Programs",
                "Systems",
                "Milestones",
                "Events",
                "Discoveries",
                "Dialogue entries",
                "Images"
            },
            CatalogDefinitionRegistry.All.Select(definition => definition.Category));
    }

    [Fact]
    public void EveryCatalog_HasValidOverviewAndDetailMetadata()
    {
        foreach (var definition in CatalogDefinitionRegistry.All)
        {
            Assert.NotEmpty(definition.Columns);
            Assert.Contains(definition.Filters, filter => filter.Id == "All");
            Assert.Contains(definition.Filters, filter => filter.Id == "Drafts");
            Assert.Contains(definition.Filters, filter => filter.Id == "Invalid");
            Assert.NotEmpty(definition.Sorts);
            Assert.NotEmpty(definition.DetailSections);

            foreach (var column in definition.Columns)
                Assert.NotNull(typeof(CatalogRow).GetProperty(column.BindingPath));
        }
    }

    [Theory]
    [InlineData("Servers", "Network")]
    [InlineData("Connections", "Network")]
    [InlineData("Capabilities", "Progression")]
    [InlineData("Programs", "Progression")]
    [InlineData("Systems", "Progression")]
    [InlineData("Milestones", "Progression")]
    [InlineData("Events", "Narrative")]
    [InlineData("Discoveries", "Narrative")]
    [InlineData("Dialogue entries", "Narrative")]
    [InlineData("Images", "Narrative")]
    public void Get_ReturnsCatalogDefinitionForCategory(string category, string expectedGroup)
    {
        var definition = CatalogDefinitionRegistry.Get(category);

        Assert.Equal(expectedGroup, definition.Group);
        Assert.Equal(category, definition.Category);
    }

    [Fact]
    public void NetworkOverviewLists_OmitConnectionsColumns()
    {
        Assert.DoesNotContain(
            CatalogDefinitionRegistry.Get("Servers").Columns,
            column => column.BindingPath == nameof(CatalogRow.Connections));
        Assert.DoesNotContain(
            CatalogDefinitionRegistry.Get("Connections").Columns,
            column => column.BindingPath == nameof(CatalogRow.Connections));
    }

    [Fact]
    public void Get_ThrowsForCatalogOutsideF2Scope()
    {
        Assert.Throws<KeyNotFoundException>(() => CatalogDefinitionRegistry.Get("Factions"));
    }

    [Fact]
    public void CatalogReferenceViewModel_NavigatesToReferencedCatalogItem()
    {
        string? navigatedCategory = null;
        string? navigatedItemId = null;
        var reference = new CatalogReferenceViewModel(
            "Milestones",
            "tutorial.network.first-hack",
            "First network hack",
            "Granted by",
            (category, itemId) =>
            {
                navigatedCategory = category;
                navigatedItemId = itemId;
            });

        reference.NavigateCommand.Execute(null);

        Assert.Equal("Milestones", navigatedCategory);
        Assert.Equal("tutorial.network.first-hack", navigatedItemId);
        Assert.Equal("Granted by", reference.Relationship);
    }

    [Fact]
    public void DetailSectionViewModel_CanCollapseAndExpand()
    {
        var section = new CatalogDetailSectionViewModel(
            new CatalogDetailSectionDefinition("identity", "Identity"));

        Assert.True(section.IsExpanded);

        section.IsExpanded = false;

        Assert.False(section.IsExpanded);
        Assert.Equal("Identity", section.Title);
    }
}
