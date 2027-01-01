using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Schema;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Advanced JSON mode over one shared content document. Valid JSON replaces the
/// backing document immediately; invalid JSON stays as editor state and never
/// overwrites the last valid backing document.
/// </summary>
public sealed partial class ContentJsonEditorViewModel : ObservableObject
{
    private readonly ContentDocument document;
    private readonly ContentJsonSchema? schema;
    private readonly Func<string, IReadOnlyList<string>>? referenceIds;
    private readonly Action onChanged;
    private string text;
    private bool isValid = true;
    private string status = "Valid JSON";
    private IReadOnlyList<ContentDiagnostic> diagnostics = [];

    public ContentJsonEditorViewModel(
        ContentDocument document,
        ContentJsonSchema? schema,
        Func<string, IReadOnlyList<string>>? referenceIds,
        Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(onChanged);
        this.document = document;
        this.schema = schema;
        this.referenceIds = referenceIds;
        this.onChanged = onChanged;
        text = document.Serialize();
        Evaluate(notify: false, applyToDocument: false);
    }

    public string DocumentPath => document.RelativePath;

    public string Text
    {
        get => text;
        set
        {
            var incoming = value ?? string.Empty;
            if (string.Equals(text, incoming, StringComparison.Ordinal))
                return;
            text = incoming;
            OnPropertyChanged();
            Evaluate(notify: true, applyToDocument: true);
        }
    }

    public bool IsValid
    {
        get => isValid;
        private set => SetProperty(ref isValid, value);
    }

    public string Status
    {
        get => status;
        private set => SetProperty(ref status, value);
    }

    public IReadOnlyList<ContentDiagnostic> Diagnostics
    {
        get => diagnostics;
        private set => SetProperty(ref diagnostics, value);
    }

    [RelayCommand]
    private void Format()
    {
        try
        {
            var parsed = ContentJsonDocument.Parse(Text);
            var formatted = parsed.Serialize();
            if (!string.Equals(formatted, Text, StringComparison.Ordinal))
                Text = formatted;
        }
        catch (ContentJsonParseException)
        {
            // Keep the invalid draft and its diagnostic untouched.
        }
    }

    public IReadOnlyList<ContentCompletionSuggestion> GetCompletions(int caretOffset) =>
        ContentJsonCompletionProvider.GetCompletions(Text, caretOffset, schema, referenceIds);

    public void ReloadFromDocument()
    {
        var next = document.Serialize();
        if (!string.Equals(text, next, StringComparison.Ordinal))
        {
            text = next;
            OnPropertyChanged(nameof(Text));
        }
        Evaluate(notify: false, applyToDocument: false);
    }

    private void Evaluate(bool notify, bool applyToDocument)
    {
        ContentJsonDocument parsed;
        try
        {
            parsed = ContentJsonDocument.Parse(text);
        }
        catch (ContentJsonParseException exception)
        {
            IsValid = false;
            Diagnostics =
            [
                new ContentDiagnostic(
                    ContentDiagnosticSeverity.Error,
                    "content.json-syntax",
                    exception.Message,
                    SourceFile: document.RelativePath,
                    JsonPath: exception.JsonPath,
                    Line: exception.Line,
                    Column: exception.Column)
            ];
            Status = exception.Message;
            if (notify)
                onChanged();
            return;
        }

        IsValid = true;
        Diagnostics = [];
        Status = "Valid JSON";
        if (applyToDocument)
            document.ReplaceJson(parsed);
        if (notify)
            onChanged();
    }
}
