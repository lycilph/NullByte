using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;
using System.Text.Json;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentJsonEditorTests
{
    [Fact]
    public void JsonEditor_ValidText_UpdatesSharedDocumentAndPreservesComments()
    {
        var viewModel = CreateViewModel();
        SelectBalance(viewModel);
        viewModel.ShowJsonEditorCommand.Execute(null);
        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);
        var document = viewModel.Workspace.FindDocumentBySection("balance")!;

        Assert.True(editor.IsValid);
        Assert.Equal("Valid JSON", editor.Status);
        Assert.Contains("// Hacking chance", editor.Text, StringComparison.Ordinal);

        editor.Text = editor.Text.Replace("\"hackBalanceFactor\": 240", "\"hackBalanceFactor\": 241", StringComparison.Ordinal);

        Assert.True(editor.IsValid);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.Contains("\"hackBalanceFactor\": 241", document.Serialize(), StringComparison.Ordinal);
        Assert.Contains("// Hacking chance", document.Serialize(), StringComparison.Ordinal);
        Assert.Empty(viewModel.Diagnostics);
    }

    [Fact]
    public void JsonEditor_InvalidText_KeepsLastValidDocumentAndReportsLineColumn()
    {
        var viewModel = CreateViewModel();
        viewModel.ShowJsonEditorCommand.Execute(null);
        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);
        var document = viewModel.Workspace.FindDocumentBySection("narrative.entries")!;
        var original = document.Serialize();

        editor.Text = "{\n  \"entries\": [\n";

        Assert.False(editor.IsValid);
        Assert.Equal(original, document.Serialize());
        var syntax = Assert.Single(viewModel.Diagnostics, diagnostic => diagnostic.Code == "content.json-syntax");
        Assert.Equal("narrative-entries.json", syntax.SourceFile);
        Assert.Equal(3, syntax.Line);
        Assert.NotNull(syntax.Column);
        Assert.False(viewModel.ShowStructuredEditorCommand.CanExecute(null));
        Assert.Equal(ContentEditorMode.Json, viewModel.Mode);

        editor.Text = original;

        Assert.True(editor.IsValid);
        Assert.True(viewModel.ShowStructuredEditorCommand.CanExecute(null));
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.Code == "content.json-syntax");
        viewModel.ShowStructuredEditorCommand.Execute(null);
        Assert.Equal(ContentEditorMode.Structured, viewModel.Mode);
    }

    [Fact]
    public void JsonEditor_SchemaInvalidText_StillAppliesAndReportsLocatedSchemaDiagnostic()
    {
        var viewModel = CreateViewModel();
        SelectBalance(viewModel);
        viewModel.ShowJsonEditorCommand.Execute(null);
        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);

        editor.Text = editor.Text.Replace(
            "\"hackBalanceFactor\": 240",
            "\"hackBalanceFactor\": \"oops\"",
            StringComparison.Ordinal);

        Assert.True(editor.IsValid);
        var schema = Assert.Single(
            viewModel.Diagnostics,
            diagnostic => diagnostic.Code == ContentJsonSchemaValidator.DiagnosticCode &&
                diagnostic.JsonPath == "/hackBalanceFactor");
        Assert.True(schema.Line > 0);
        Assert.True(schema.Column > 0);
        Assert.Contains("Expected a number", schema.Message, StringComparison.Ordinal);
        Assert.True(viewModel.ShowStructuredEditorCommand.CanExecute(null));
    }

    [Fact]
    public void JsonEditor_Format_NormalizesValidTextAndLeavesInvalidTextUntouched()
    {
        var viewModel = CreateViewModel();
        SelectBalance(viewModel);
        viewModel.ShowJsonEditorCommand.Execute(null);
        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);
        var ordered = editor.Text;
        editor.Text = "  " + ordered.TrimStart() + "\n\n";

        editor.FormatCommand.Execute(null);

        Assert.Equal(ordered, editor.Text);

        var invalid = "{ not json";
        editor.Text = invalid;
        editor.FormatCommand.Execute(null);
        Assert.Equal(invalid, editor.Text);
        Assert.False(editor.IsValid);
    }

    [Fact]
    public void JsonEditor_ReopenAfterStructuredEdit_ReloadsLatestDocument()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == "system.initialization");
        var field = Assert.IsType<ContentDefinitionEditorViewModel>(viewModel.DefinitionEditor).FindField("textTemplate")!;
        field.Value = "Structured update.";
        viewModel.ShowJsonEditorCommand.Execute(null);

        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);
        Assert.Contains("Structured update.", editor.Text, StringComparison.Ordinal);

        viewModel.ShowStructuredEditorCommand.Execute(null);
        Assert.Equal(ContentEditorMode.Structured, viewModel.Mode);
        viewModel.ShowJsonEditorCommand.Execute(null);
        Assert.Same(editor, viewModel.JsonEditor);
    }

    [Fact]
    public void Completions_SuggestSchemaPropertiesEnumValuesAndContentIds()
    {
        var narrativeSchema = ContentJsonSchemaCatalog.GetSchema("narrative.entries")!;
        var keyText = "{\n  \"";
        var keySuggestions = ContentJsonCompletionProvider.GetCompletions(
            keyText,
            keyText.Length,
            narrativeSchema);

        Assert.Contains(keySuggestions, suggestion => suggestion.Text == "\"entries\"");
        Assert.DoesNotContain(keySuggestions, suggestion => suggestion.Text == "\"unlocks\"");
        Assert.All(keySuggestions, suggestion =>
        {
            Assert.Equal(4, suggestion.ReplacementStart);
            Assert.Equal(keyText.Length - 4, suggestion.ReplacementLength);
        });

        var existingKeyText = "{\n  \"entries\": [],\n  \"";
        var remainingKeys = ContentJsonCompletionProvider.GetCompletions(
            existingKeyText,
            existingKeyText.Length,
            narrativeSchema);
        Assert.DoesNotContain(remainingKeys, suggestion => suggestion.Text == "\"entries\"");

        var programSchema = ContentJsonSchemaCatalog.GetSchema("programs")!;
        var enumText = "{\n  \"programs\": [\n    {\n      \"category\": \"";
        var enumSuggestions = ContentJsonCompletionProvider.GetCompletions(
            enumText,
            enumText.Length,
            programSchema);
        Assert.Contains(enumSuggestions, suggestion => suggestion.Text == "\"network\"");
        Assert.Contains(enumSuggestions, suggestion => suggestion.Text == "\"portOpener\"");

        var viewModel = CreateViewModel();
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item => item.Registration.Identifier == "network.servers");
        viewModel.ShowJsonEditorCommand.Execute(null);
        var editor = Assert.IsType<ContentJsonEditorViewModel>(viewModel.JsonEditor);
        var servers = viewModel.Workspace.FindDocumentBySection("network.servers")!;
        var hostname = ((ContentJsonObject)((ContentJsonArray)((ContentJsonObject)servers.Root)
            .Get("servers")!).Items[0].Value).Get("hostname") is ContentJsonScalar hostnameScalar
                ? hostnameScalar.StringValue!
                : throw new InvalidOperationException("Missing server hostname.");
        var idText = "{\n  \"servers\": [\n    {\n      \"hostname\": \"";
        editor.Text = idText;
        var idSuggestions = editor.GetCompletions(idText.Length);
        Assert.Contains(idSuggestions, suggestion => suggestion.Text == JsonSerializer.Serialize(hostname));
    }

    [Fact]
    public void Completions_IncompletePropertyQuoteOnNewLine_ReplacesOnlyCurrentQuote()
    {
        var schema = ContentJsonSchemaCatalog.GetSchema("narrative.entries")!;
        var text = "{\n  \"\n  \"entries\": []\n}";
        var caret = text.IndexOf('"', 3) + 1;

        var suggestions = ContentJsonCompletionProvider.GetCompletions(text, caret, schema);

        Assert.Contains(suggestions, suggestion => suggestion.Text == "\"entries\"");
        Assert.All(suggestions, suggestion =>
        {
            Assert.Equal(caret - 1, suggestion.ReplacementStart);
            Assert.Equal(1, suggestion.ReplacementLength);
        });
    }

    [Fact]
    public void Completions_IncompleteValueQuoteOnNewLine_ReplacesOnlyCurrentQuote()
    {
        var schema = ContentJsonSchemaCatalog.GetSchema("programs")!;
        var text = "{\n  \"programs\": [\n    {\n      \"category\": \"\n    }\n  ]\n}";
        var quote = text.IndexOf("\"category\": \"", StringComparison.Ordinal) + "\"category\": ".Length;
        var caret = quote + 1;

        var suggestions = ContentJsonCompletionProvider.GetCompletions(text, caret, schema);

        Assert.Contains(suggestions, suggestion => suggestion.Text == "\"network\"");
        Assert.All(suggestions, suggestion =>
        {
            Assert.Equal(quote, suggestion.ReplacementStart);
            Assert.Equal(1, suggestion.ReplacementLength);
        });
    }

    [Fact]
    public void Completions_IncompletePropertyQuoteBeforeExistingPropertyOnSameLine_ReplacesOnlyCurrentQuote()
    {
        var schema = ContentJsonSchemaCatalog.GetSchema("narrative.entries")!;
        var text = "{\"\"entries\": []}";
        const int caret = 2;

        var suggestions = ContentJsonCompletionProvider.GetCompletions(text, caret, schema);

        Assert.Contains(suggestions, suggestion => suggestion.Text == "\"entries\"");
        Assert.All(suggestions, suggestion =>
        {
            Assert.Equal(1, suggestion.ReplacementStart);
            Assert.Equal(1, suggestion.ReplacementLength);
        });
    }

    [Fact]
    public void ReferenceIds_MapAuthoredCollections()
    {
        var viewModel = CreateViewModel();

        Assert.Contains("host.controls", viewModel.GetReferenceIds("unlockId"));
        Assert.Contains("system.initialization", viewModel.GetReferenceIds("entryId"));
        Assert.Contains("n00dles", viewModel.GetReferenceIds("hostname"));
        Assert.Contains("kestrel-ix", viewModel.GetReferenceIds("hardwareId"));
    }

    private static ContentEditorWorkspaceViewModel CreateViewModel() =>
        new(
            ContentPackWorkspace.Load(ContentLoader.DefaultDirectory),
            ContentTypeCatalog.CreateDefault());

    private static void SelectBalance(ContentEditorWorkspaceViewModel viewModel)
    {
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(
            item => item.Registration.Identifier == "balance.balance");
    }
}
