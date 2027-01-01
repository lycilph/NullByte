using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Tables;

public sealed class BalanceRowViewModel : ObservableObject
{
    private readonly Action<BalanceRowViewModel> edited;
    private ContentJsonProperty property;
    private string value;
    private string? error;
    private string description;
    private bool isHighlighted;

    internal BalanceRowViewModel(ContentJsonProperty property, Action<BalanceRowViewModel> edited)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(edited);
        this.property = property;
        this.edited = edited;
        description = string.Empty;
        value = string.Empty;
        Sync(property);
    }

    public string Key => property.Name;

    public string Description
    {
        get => description;
        private set => SetProperty(ref description, value);
    }

    public string Value
    {
        get => value;
        set
        {
            var incoming = value ?? string.Empty;
            if (!IsEditable)
                return;

            var normalized = incoming.Trim();
            if (!ContentJsonScalar.IsValidNumberLiteral(normalized))
            {
                SetProperty(ref this.value, incoming);
                Error = $"'{incoming}' is not a valid JSON number.";
                return;
            }

            var next = ContentJsonScalar.FromNumber(normalized);
            var current = (ContentJsonScalar)property.Value;
            var changed = !string.Equals(current.RawText, next.RawText, StringComparison.Ordinal);
            SetProperty(ref this.value, normalized);
            Error = null;
            if (!changed)
                return;

            property.Value = next;
            edited(this);
        }
    }

    public string? Error
    {
        get => error;
        private set => SetProperty(ref error, value);
    }

    public bool IsEditable => property.Value is ContentJsonScalar { Kind: ContentJsonNodeKind.Number };

    public bool HasText => Value.Length > 0;

    public bool IsHighlighted
    {
        get => isHighlighted;
        internal set => SetProperty(ref isHighlighted, value);
    }

    internal void Sync(ContentJsonProperty source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var previousEditable = IsEditable;
        property = source;
        Description = BalanceComments.Describe(source.LeadingComments);
        var display = ReadDisplayValue(source.Value);
        if (SetProperty(ref value, display, nameof(Value)))
            OnPropertyChanged(nameof(HasText));
        Error = null;
        if (previousEditable != IsEditable)
            OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(Key));
    }

    private static string ReadDisplayValue(ContentJsonNode node) =>
        node switch
        {
            ContentJsonScalar scalar => scalar.RawText,
            _ => new ContentJsonDocument(node, [], []).Serialize().TrimEnd('\n')
        };

    internal static string FormatCommentForDisplay(string comment)
    {
        var text = comment.Trim();
        if (text.StartsWith("//", StringComparison.Ordinal))
            return text[2..].Trim();
        if (text.StartsWith("/*", StringComparison.Ordinal) && text.EndsWith("*/", StringComparison.Ordinal))
            return text[2..^2].Trim();
        return text;
    }
}

internal static class BalanceComments
{
    public static (string? Heading, string Description) Split(IReadOnlyList<string> leadingComments)
    {
        var comments = leadingComments
            .Select(BalanceRowViewModel.FormatCommentForDisplay)
            .Where(text => text.Length > 0)
            .ToArray();
        if (comments.Length == 0)
            return (null, string.Empty);
        if (comments.Length == 1)
            return (null, comments[0]);
        return (
            string.Join(" ", comments[..^1]),
            comments[^1]);
    }

    public static string Describe(IReadOnlyList<string> leadingComments) => Split(leadingComments).Description;
}
