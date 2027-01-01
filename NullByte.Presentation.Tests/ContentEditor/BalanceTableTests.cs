using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Tables;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class BalanceTableTests
{
    [Fact]
    public void Table_CheckedInContent_GroupsByLeadingComments()
    {
        var table = CreateTable(ContentLoader.DefaultDirectory, out _);

        var rows = table.Groups.SelectMany(group => group.Rows).ToArray();
        Assert.Equal(78, rows.Length);
        Assert.Equal(12, table.Groups.Count);
        var first = table.Groups[0];
        Assert.Equal("Hacking chance", first.Heading);
        Assert.Equal("hackChanceSkillFactor", first.Rows[0].Key);
        Assert.Contains("Player skill is multiplied", first.Rows[0].Description, StringComparison.Ordinal);
        Assert.All(rows, row => Assert.False(string.IsNullOrWhiteSpace(row.Description)));
        Assert.All(rows, row => Assert.True(row.IsEditable));
        Assert.Contains(table.Groups, group => group.Heading == "Cloud servers");
    }

    [Fact]
    public void EditValue_ValidNumber_UpdatesDocumentAndPreservesComments()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var changes = new List<string>();
        var table = new BalanceTableViewModel(workspace, () => changes.Add("edited"));
        var row = FindRow(table, "hackBalanceFactor");
        var document = workspace.FindDocumentBySection("balance")!;
        var root = Assert.IsType<ContentJsonObject>(document.Root);

        row.Value = "300";

        Assert.Null(row.Error);
        Assert.Single(changes);
        Assert.Equal("300", Assert.IsType<ContentJsonScalar>(root.Get("hackBalanceFactor")).RawText);
        Assert.True(document.IsDirty);
        var serialized = document.Serialize();
        Assert.Contains("// Hacking money", serialized, StringComparison.Ordinal);
        Assert.Contains("// Divisor used to calculate", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void EditValue_InvalidText_KeepsBackingDocumentUnchanged()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var changes = new List<string>();
        var table = new BalanceTableViewModel(workspace, () => changes.Add("edited"));
        var row = FindRow(table, "hackBalanceFactor");
        var document = workspace.FindDocumentBySection("balance")!;

        row.Value = "not-a-number";

        Assert.NotNull(row.Error);
        Assert.Contains("not a valid JSON number", row.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(changes);
        Assert.False(document.IsDirty);
        Assert.Contains("\"hackBalanceFactor\": 240", document.Serialize(), StringComparison.Ordinal);
    }

    [Fact]
    public void EditValue_NonNumericValue_RendersReadOnlyJson()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var root = Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("balance")!.Root);
        root.FindProperty("hackBalanceFactor")!.Value = new ContentJsonObject();
        var changes = new List<string>();
        var table = new BalanceTableViewModel(workspace, () => changes.Add("edited"));
        var row = FindRow(table, "hackBalanceFactor");

        Assert.False(row.IsEditable);
        Assert.Equal("{}", row.Value);
        row.Value = "12";
        Assert.Empty(changes);
        Assert.IsType<ContentJsonObject>(root.Get("hackBalanceFactor"));
    }

    [Fact]
    public void Search_FiltersByKeyAndDescriptionAndReportsNoMatch()
    {
        var table = CreateTable(ContentLoader.DefaultDirectory, out _);

        table.SearchText = "cloudServerMaxCount";

        var keyMatch = Assert.Single(table.Groups.SelectMany(group => group.Rows));
        Assert.Equal("cloudServerMaxCount", keyMatch.Key);
        Assert.False(table.SearchNoMatch);

        table.SearchText = "weakening";
        var descriptionMatches = table.Groups.SelectMany(group => group.Rows).ToArray();
        Assert.Contains(descriptionMatches, row => row.Key == "weakenSecurityDecrease");
        Assert.All(descriptionMatches, row =>
            Assert.Contains("weakening", row.Key + " " + row.Description, StringComparison.OrdinalIgnoreCase));

        table.SearchText = "no-such-balance-setting";
        Assert.Empty(table.Groups);
        Assert.True(table.SearchNoMatch);

        table.SearchText = string.Empty;
        Assert.Equal(78, table.Groups.SelectMany(group => group.Rows).Count());
        Assert.False(table.SearchNoMatch);
    }

    [Fact]
    public void HighlightProperty_MarksMatchingRow()
    {
        var table = CreateTable(ContentLoader.DefaultDirectory, out _);

        table.HighlightProperty("/hackBalanceFactor");

        var highlighted = Assert.Single(table.Groups.SelectMany(group => group.Rows), row => row.IsHighlighted);
        Assert.Equal("hackBalanceFactor", highlighted.Key);
        Assert.Same(highlighted, table.SelectedRow);
    }

    [Fact]
    public void Refresh_AfterDocumentReplacement_RebuildsRowsFromCurrentDocument()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var table = new BalanceTableViewModel(workspace, () => { });
        var document = workspace.FindDocumentBySection("balance")!;
        var parsed = ContentJsonDocument.Parse(document.Serialize().Replace("240", "999", StringComparison.Ordinal));
        document.ReplaceJson(parsed);

        table.Refresh();

        Assert.Equal("999", FindRow(table, "hackBalanceFactor").Value);
    }

    [Fact]
    public void Registration_DefaultsToListFormAndCatalogAssignsArchetypes()
    {
        var registration = new ContentTypeRegistration(
            "test.list",
            "Test",
            "test",
            "/items",
            NullByte.Presentation.ContentEditor.ContentTypeMultiplicity.Collection,
            "id");
        Assert.Equal(ContentViewArchetype.ListForm, registration.ViewArchetype);

        var byId = ContentTypeCatalog.CreateDefault().ToDictionary(item => item.Identifier, StringComparer.Ordinal);
        Assert.Equal(ContentViewArchetype.Graph, byId["network.servers"].ViewArchetype);
        Assert.Equal(ContentViewArchetype.Graph, byId["narrative.dialogues"].ViewArchetype);
        Assert.Equal(ContentViewArchetype.Graph, byId["augmentations.augmentations"].ViewArchetype);
        Assert.Equal(ContentViewArchetype.Table, byId["balance.balance"].ViewArchetype);
        Assert.Equal(ContentViewArchetype.ListForm, byId["narrative.entries"].ViewArchetype);
        Assert.Equal(ContentViewArchetype.ListForm, byId["eventRules.rules"].ViewArchetype);
    }

    private static BalanceTableViewModel CreateTable(string contentDirectory, out List<string> changes)
    {
        var list = new List<string>();
        changes = list;
        return new BalanceTableViewModel(ContentPackWorkspace.Load(contentDirectory), () => list.Add("edited"));
    }

    private static BalanceRowViewModel FindRow(BalanceTableViewModel table, string key) =>
        table.Groups.SelectMany(group => group.Rows).Single(row => row.Key == key);
}
