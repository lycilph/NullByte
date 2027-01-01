using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>Editable string or authored-content reference field over a rule object property.</summary>
public sealed class RuleFieldEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject owner;
    private readonly Action onChanged;
    private string value;

    public RuleFieldEditorViewModel(
        ContentJsonObject owner,
        RuleFieldDefinition field,
        Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver,
        Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(referenceResolver);
        ArgumentNullException.ThrowIfNull(onChanged);

        this.owner = owner;
        this.onChanged = onChanged;
        Field = field;
        Options = field.ReferenceKind == ContentReferenceKind.None
            ? []
            : referenceResolver(field.ReferenceKind);
        value = EventRuleJson.ReadString(owner, field.Name) ?? string.Empty;
    }

    public RuleFieldDefinition Field { get; }

    public string Name => Field.Name;

    public string DisplayName => Field.DisplayName;

    public string Description => Field.Description;

    public bool Required => Field.Required;

    public IReadOnlyList<RuleChoice> Options { get; }

    public bool HasOptions => Options.Count > 0;

    public string Value
    {
        get => value;
        set
        {
            var incoming = value ?? string.Empty;
            if (string.Equals(this.value, incoming, StringComparison.Ordinal))
                return;
            this.value = incoming;
            owner.Set(Field.Name, ContentJsonScalar.FromString(incoming));
            OnPropertyChanged();
            onChanged();
        }
    }
}
