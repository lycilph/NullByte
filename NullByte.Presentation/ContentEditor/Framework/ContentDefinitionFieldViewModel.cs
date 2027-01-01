using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>Editable scalar field over a shared backing property.</summary>
public sealed class ContentDefinitionFieldViewModel : ObservableObject
{
    private readonly ContentJsonProperty property;
    private readonly Action onChanged;
    private string value;
    private string? error;
    private bool isHighlighted;

    internal ContentDefinitionFieldViewModel(ContentJsonProperty property, Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(onChanged);
        if (property.Value is not ContentJsonScalar)
            throw new ArgumentException("Only scalar properties can be edited as common fields.", nameof(property));

        this.property = property;
        this.onChanged = onChanged;
        value = ReadDisplayValue((ContentJsonScalar)property.Value);
    }

    public string Name => property.Name;

    public ContentJsonNodeKind Kind => property.Value.Kind;

    public string? Error
    {
        get => error;
        private set => SetProperty(ref error, value);
    }

    public bool IsHighlighted
    {
        get => isHighlighted;
        internal set => SetProperty(ref isHighlighted, value);
    }

    public string Value
    {
        get => value;
        set
        {
            var incoming = value ?? string.Empty;
            if (!TryCreateNode(incoming, out var node, out var normalized, out var applyError))
            {
                SetProperty(ref this.value, incoming, nameof(Value));
                Error = applyError;
                return;
            }

            var changed = HasChanged((ContentJsonScalar)property.Value, node);
            SetProperty(ref this.value, normalized, nameof(Value));
            Error = null;
            if (!changed)
                return;

            property.Value = node;
            onChanged();
        }
    }

    private bool TryCreateNode(
        string incoming,
        out ContentJsonScalar node,
        out string normalized,
        out string? validationError)
    {
        var current = (ContentJsonScalar)property.Value;
        switch (current.Kind)
        {
            case ContentJsonNodeKind.String:
                node = ContentJsonScalar.FromString(incoming);
                normalized = incoming;
                validationError = null;
                return true;

            case ContentJsonNodeKind.Number:
                normalized = incoming.Trim();
                if (!ContentJsonScalar.IsValidNumberLiteral(normalized))
                {
                    node = null!;
                    validationError = $"'{incoming}' is not a valid JSON number.";
                    return false;
                }
                node = ContentJsonScalar.FromNumber(normalized);
                validationError = null;
                return true;

            case ContentJsonNodeKind.Boolean:
                normalized = incoming.Trim().ToLowerInvariant();
                if (normalized is not ("true" or "false"))
                {
                    node = null!;
                    validationError = "Expected 'true' or 'false'.";
                    return false;
                }
                node = ContentJsonScalar.FromBoolean(normalized == "true");
                validationError = null;
                return true;

            case ContentJsonNodeKind.Null:
                normalized = incoming.Trim();
                if (!string.Equals(normalized, "null", StringComparison.Ordinal))
                {
                    node = null!;
                    validationError = "Expected 'null'.";
                    return false;
                }
                node = ContentJsonScalar.CreateNull();
                validationError = null;
                return true;

            default:
                throw new InvalidOperationException($"Unsupported scalar kind '{current.Kind}'.");
        }
    }

    private static bool HasChanged(ContentJsonScalar current, ContentJsonScalar updated) =>
        current.Kind switch
        {
            ContentJsonNodeKind.String =>
                !string.Equals(current.StringValue ?? string.Empty, updated.StringValue ?? string.Empty, StringComparison.Ordinal),
            _ => !string.Equals(current.RawText, updated.RawText, StringComparison.Ordinal)
        };

    private static string ReadDisplayValue(ContentJsonScalar scalar) =>
        scalar.Kind switch
        {
            ContentJsonNodeKind.String => scalar.StringValue ?? string.Empty,
            _ => scalar.RawText
        };
}
