using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentEditorWorkspaceViewModelTests
{
    private static readonly ContentTypeRegistration[] TestRegistrations =
    [
        new(
            "activities.courses",
            "Courses",
            "activities.courses",
            "/courses",
            ContentTypeMultiplicity.Collection,
            "id",
            "name",
            [new("ID", "id"), new("Name", "name")]),
        new(
            "narrative.entries",
            "Narrative entries",
            "narrative.entries",
            "/entries",
            ContentTypeMultiplicity.Collection,
            "id"),
        new(
            "balance",
            "Balance",
            "balance",
            string.Empty,
            ContentTypeMultiplicity.Single)
    ];

    [Fact]
    public void Constructor_LoadsNavigationAndFirstOverview()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);

        Assert.Equal(["Courses", "Narrative entries", "Balance"], viewModel.ContentTypes.Select(item => item.DisplayName));
        Assert.Equal([8, 16, 1], viewModel.ContentTypes.Select(item => item.DefinitionCount));
        Assert.Equal("Courses", viewModel.SelectedContentType!.DisplayName);
        Assert.Equal(8, viewModel.OverviewItems.Count);
        Assert.Equal("Computer Science", viewModel.OverviewItems[0].Title);
        Assert.Null(viewModel.SelectedDefinition);
        Assert.Null(viewModel.DefinitionEditor);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public void SearchText_FiltersOverviewAndClearsSelectionWhenHidden()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "algorithms");
        Assert.NotNull(viewModel.DefinitionEditor);

        viewModel.SearchText = "alg";
        Assert.Equal("algorithms", Assert.Single(viewModel.OverviewItems).Identity);
        Assert.NotNull(viewModel.SelectedDefinition);
        Assert.NotNull(viewModel.DefinitionEditor);

        viewModel.SearchText = "no-such-course";
        Assert.Empty(viewModel.OverviewItems);
        Assert.Null(viewModel.SelectedDefinition);
        Assert.Null(viewModel.DefinitionEditor);
    }

    [Fact]
    public void SelectDefinition_EditsScalarFieldAndUpdatesSharedDocument()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[1];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "system.initialization");
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        Assert.Equal(["id", "textTemplate"], editor.Fields.Select(field => field.Name));

        var template = editor.FindField("textTemplate")!;
        template.Value = "Updated initialization text.";

        Assert.Null(template.Error);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.Contains("narrative-entries.json", viewModel.DirtyDocumentPaths);
        Assert.Contains(
            "Updated initialization text.",
            viewModel.Workspace.FindDocumentBySection("narrative.entries")!.Serialize(),
            StringComparison.Ordinal);
        Assert.Empty(viewModel.Diagnostics);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void EditingFieldToInvalidValue_PreservesBackingDocumentAndShowsError()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[2];
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        var field = editor.FindField("hackBalanceFactor")!;

        field.Value = "not-a-number";

        Assert.NotNull(field.Error);
        Assert.Contains("not a valid JSON number", field.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.Contains(
            "\"hackBalanceFactor\": 240",
            viewModel.Workspace.FindDocumentBySection("balance")!.Serialize(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EditingDefinitionField_UpdatesOverviewItemInPlaceAndKeepsSelection()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        var selected = viewModel.OverviewItems.Single(item => item.Identity == "algorithms");
        viewModel.SelectedDefinition = selected;
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        var overviewItems = viewModel.OverviewItems;

        var name = editor.FindField("name")!;
        name.Value = "Algorithms Updated";

        Assert.Same(overviewItems, viewModel.OverviewItems);
        Assert.Same(selected, viewModel.SelectedDefinition);
        Assert.Same(editor, viewModel.DefinitionEditor);
        Assert.Equal("Algorithms Updated", selected.Title);
        Assert.Contains(selected.Columns, column => column.Header == "Name" && column.Value == "Algorithms Updated");
    }

    [Fact]
    public void EditingSingleDefinitionField_ChangesDocumentAndKeepsEditorInstance()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[2];
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        Assert.Contains(editor.Fields, field => field.Name == "hackBalanceFactor");

        var field = editor.FindField("hackBalanceFactor")!;
        field.Value = "241";

        Assert.Null(field.Error);
        Assert.Same(editor, viewModel.DefinitionEditor);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.Contains(
            "// Hacking chance",
            viewModel.Workspace.FindDocumentBySection("balance")!.Serialize(),
            StringComparison.Ordinal);
        Assert.Contains(
            "\"hackBalanceFactor\": 241",
            viewModel.Workspace.FindDocumentBySection("balance")!.Serialize(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EditingField_RefreshesValidationDiagnostics()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[1];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "system.initialization");
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        var id = editor.FindField("id")!;

        id.Value = string.Empty;

        Assert.True(viewModel.HasErrors);
        Assert.Contains(
            viewModel.Diagnostics,
            diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Error &&
                diagnostic.Code == "content.field.required" &&
                diagnostic.SourceFile == "narrative-entries.json" &&
                diagnostic.JsonPath == "/entries/0/id");
        Assert.Null(viewModel.Workspace.ValidatedSetup);

        id.Value = "system.initialization";

        Assert.False(viewModel.HasErrors);
        Assert.Empty(viewModel.Diagnostics);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void SelectedDiagnostic_NavigatesToOwningContentAndHighlightsProperty()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        var balance = Assert.IsType<ContentJsonObject>(
            viewModel.Workspace.FindDocumentBySection("balance")!.Root);
        balance.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(-1));
        viewModel.ValidateCommand.Execute(null);
        var diagnostic = Assert.Single(viewModel.Diagnostics);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];

        viewModel.SelectedDiagnostic = diagnostic;

        Assert.Same(viewModel.ContentTypes[2], viewModel.SelectedContentType);
        Assert.Equal("/hackBalanceFactor", viewModel.SelectedPropertyPath);
        Assert.NotNull(viewModel.DefinitionEditor);
        Assert.True(viewModel.DefinitionEditor!.FindField("hackBalanceFactor")!.IsHighlighted);
    }

    [Fact]
    public void CreateDefinition_PopulatesAllSchemaFieldsAndShowsThemInDefinitionEditor()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];

        viewModel.CreateDefinitionCommand.Execute(null);

        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        Assert.Equal(
            ["id", "name", "kind", "costPerSecond", "experiencePerSecond", "allowedFacilityIds"],
            editor.Fields.Select(field => field.Name));
        Assert.Equal("new", editor.FindField("id")!.Value);
        Assert.Equal("New Courses", editor.FindField("name")!.Value);
        Assert.Equal("university", editor.FindField("kind")!.Value);
        Assert.Equal("0", editor.FindField("costPerSecond")!.Value);
        Assert.Equal("{}", editor.FindField("experiencePerSecond")!.Value);
        Assert.Equal("[]", editor.FindField("allowedFacilityIds")!.Value);
        var document = viewModel.Workspace.FindDocumentBySection("activities.courses")!;
        var courses = Assert.IsType<ContentJsonArray>(Assert.IsType<ContentJsonObject>(document.Root).Get("courses"));
        var created = Assert.IsType<ContentJsonObject>(courses.Items[^1].Value);
        Assert.Equal(
            ["id", "name", "kind", "costPerSecond", "experiencePerSecond", "allowedFacilityIds"],
            created.Properties.Select(property => property.Name));
    }

    [Fact]
    public void EditingComplexDefinitionField_UpdatesBackingDocumentAndRejectsInvalidJson()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "algorithms");
        var field = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor)
            .FindField("experiencePerSecond")!;

        field.Value = "{\"hacking\": 1}";

        Assert.Null(field.Error);
        var document = viewModel.Workspace.FindDocumentBySection("activities.courses")!;
        Assert.Contains("\"hacking\": 1", document.Serialize(), StringComparison.Ordinal);
        Assert.Empty(viewModel.Diagnostics);

        field.Value = "{\"hacking\":";

        Assert.NotNull(field.Error);
        Assert.Equal("{\"hacking\":", field.Value);
        Assert.Contains("\"hacking\": 1", document.Serialize(), StringComparison.Ordinal);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void EditingDiscovery_AutomaticallyAddsMatchingSeededFileAndUpdatesItsContent()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateDefaultViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.discoveries");
        viewModel.CreateDefinitionCommand.Execute(null);
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        var filesDocument = viewModel.Workspace.FindDocumentBySection("network.files")!;
        var files = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(filesDocument.Root).Get("files"));

        editor.FindField("textTemplate")!.Value = "This is a test";
        editor.FindField("hostname")!.Value = "sigma-cosmetics";
        editor.FindField("path")!.Value = "msg/editor-auto-test.txt";

        var seeded = files.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .Single(file => ReadString(file, "path") == "msg/editor-auto-test.txt");
        Assert.Equal("dcf0f596-ae64-addb-280a-c8a80b85623d", ReadString(seeded, "serverId"));
        Assert.Equal("This is a test", ReadString(seeded, "content"));
        Assert.Contains("network-files.json", viewModel.DirtyDocumentPaths);
        Assert.Empty(viewModel.Diagnostics);

        editor.FindField("textTemplate")!.Value = "Updated discovery text";

        Assert.Single(
            files.Items,
            item => item.Value is ContentJsonObject file &&
                ReadString(file, "path") == "msg/editor-auto-test.txt");
        Assert.Equal("Updated discovery text", ReadString(seeded, "content"));
    }

    [Fact]
    public void EditingExistingDiscovery_DoesNotOverwriteExistingSeededFile()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateDefaultViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.discoveries");
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item =>
            item.Identity == "archive.project-profile");
        var editor = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor);
        var files = Assert.IsType<ContentJsonArray>(Assert.IsType<ContentJsonObject>(
            viewModel.Workspace.FindDocumentBySection("network.files")!.Root).Get("files"));
        var seeded = files.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .Single(file => ReadString(file, "path") == "etc/system/profile.cfg");
        var originalContent = ReadString(seeded, "content");

        editor.FindField("textTemplate")!.Value = "Updated discovery text";

        Assert.Equal(originalContent, ReadString(seeded, "content"));
    }

    [Fact]
    public void CreateDefinition_AddsUniqueEntryRefreshesOverviewCountsAndDirtyState()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        Assert.True(viewModel.CreateDefinitionCommand.CanExecute(null));

        viewModel.CreateDefinitionCommand.Execute(null);

        Assert.Equal(9, viewModel.OverviewItems.Count);
        Assert.Equal(9, viewModel.ContentTypes[0].DefinitionCount);
        Assert.Equal("new", viewModel.SelectedDefinition!.Identity);
        Assert.Equal("New Courses", viewModel.SelectedDefinition.Title);
        Assert.True(viewModel.HasUnsavedChanges);

        viewModel.CreateDefinitionCommand.Execute(null);

        Assert.Equal(10, viewModel.OverviewItems.Count);
        Assert.Equal("new-2", viewModel.SelectedDefinition!.Identity);
    }

    [Fact]
    public void DuplicateDefinition_ClonesSelectedEntryAfterOriginalWithUniqueIdentity()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "algorithms");
        Assert.True(viewModel.DuplicateDefinitionCommand.CanExecute(null));

        viewModel.DuplicateDefinitionCommand.Execute(null);

        Assert.Equal(9, viewModel.OverviewItems.Count);
        Assert.Equal("algorithms-copy", viewModel.SelectedDefinition!.Identity);
        Assert.Equal(viewModel.OverviewItems[2].Identity, viewModel.SelectedDefinition.Identity);
        var document = viewModel.Workspace.FindDocumentBySection("activities.courses")!;
        var root = Assert.IsType<ContentJsonObject>(document.Root);
        var courses = Assert.IsType<ContentJsonArray>(root.Get("courses"));
        Assert.Equal(9, courses.Items.Count);
        Assert.Equal("algorithms", ((ContentJsonObject)courses.Items[1].Value).Get("id") is ContentJsonScalar value ? value.StringValue : null);
        Assert.Equal("algorithms-copy", ((ContentJsonObject)courses.Items[2].Value).Get("id") is ContentJsonScalar copy ? copy.StringValue : null);
        Assert.Equal("Algorithms", ((ContentJsonObject)courses.Items[2].Value).Get("name") is ContentJsonScalar name ? name.StringValue : null);
    }

    [Fact]
    public void DeleteDefinition_RemovesEntryAndSelectsNeighbour()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "algorithms");
        Assert.True(viewModel.DeleteDefinitionCommand.CanExecute(null));

        viewModel.DeleteDefinitionCommand.Execute(null);

        Assert.Equal(7, viewModel.OverviewItems.Count);
        Assert.Equal(7, viewModel.ContentTypes[0].DefinitionCount);
        Assert.DoesNotContain(viewModel.OverviewItems, item => item.Identity == "algorithms");
        Assert.Equal("management", viewModel.SelectedDefinition!.Identity);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public void MarkAllSaved_ClearsUnsavedState()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[0];
        viewModel.CreateDefinitionCommand.Execute(null);
        Assert.True(viewModel.HasUnsavedChanges);

        viewModel.MarkAllSaved();

        Assert.False(viewModel.HasUnsavedChanges);
        Assert.Equal(0, viewModel.DirtyDocumentCount);
        Assert.Empty(viewModel.DirtyDocumentPaths);
    }

    [Fact]
    public void SingleType_SelectsDefinitionAutomatically()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        viewModel.SelectedContentType = viewModel.ContentTypes[2];

        Assert.Single(viewModel.OverviewItems);
        Assert.NotNull(viewModel.SelectedDefinition);
        Assert.NotNull(viewModel.DefinitionEditor);
        Assert.False(viewModel.CreateDefinitionCommand.CanExecute(null));
        Assert.False(viewModel.DuplicateDefinitionCommand.CanExecute(null));
        Assert.False(viewModel.DeleteDefinitionCommand.CanExecute(null));
    }

    private static ContentEditorWorkspaceViewModel CreateViewModel(string contentDirectory) =>
        new(
            ContentPackWorkspace.Load(contentDirectory),
            TestRegistrations);

    private static ContentEditorWorkspaceViewModel CreateDefaultViewModel(string contentDirectory) =>
        new(
            ContentPackWorkspace.Load(contentDirectory),
            ContentTypeCatalog.CreateDefault());

    private static string? ReadString(ContentJsonObject obj, string property) =>
        obj.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar
            ? scalar.StringValue
            : null;
}
