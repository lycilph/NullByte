using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>Editor for one ordered event-rule effect.</summary>
public sealed class EventRuleEffectEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject node;
    private readonly Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver;
    private readonly Action onChanged;
    private readonly Action<EventRuleEffectEditorViewModel> moveUp;
    private readonly Action<EventRuleEffectEditorViewModel> moveDown;
    private readonly Action<EventRuleEffectEditorViewModel> removeRequested;
    private readonly Func<bool> canMoveUp;
    private readonly Func<bool> canMoveDown;
    private RuleChoice? selectedType;

    public EventRuleEffectEditorViewModel(
        ContentJsonObject node,
        Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver,
        Action onChanged,
        Action<EventRuleEffectEditorViewModel> moveUp,
        Action<EventRuleEffectEditorViewModel> moveDown,
        Action<EventRuleEffectEditorViewModel> removeRequested,
        Func<bool> canMoveUp,
        Func<bool> canMoveDown)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(referenceResolver);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(moveUp);
        ArgumentNullException.ThrowIfNull(moveDown);
        ArgumentNullException.ThrowIfNull(removeRequested);
        ArgumentNullException.ThrowIfNull(canMoveUp);
        ArgumentNullException.ThrowIfNull(canMoveDown);

        this.node = node;
        this.referenceResolver = referenceResolver;
        this.onChanged = onChanged;
        this.moveUp = moveUp;
        this.moveDown = moveDown;
        this.removeRequested = removeRequested;
        this.canMoveUp = canMoveUp;
        this.canMoveDown = canMoveDown;
        TypeOptions = EffectCatalogue.Effects
            .Select(definition => new RuleChoice(definition.Id, $"{definition.DisplayName} ({definition.Id})"))
            .ToArray();
        MoveUpCommand = new RelayCommand(() => this.moveUp(this), () => this.canMoveUp());
        MoveDownCommand = new RelayCommand(() => this.moveDown(this), () => this.canMoveDown());
        RemoveCommand = new RelayCommand(() => this.removeRequested(this));
        RefreshFromNode();
    }

    public ContentJsonObject Node => node;

    public IReadOnlyList<RuleChoice> TypeOptions { get; }

    public RuleChoice? SelectedType
    {
        get => selectedType;
        set
        {
            if (value is null || string.Equals(selectedType?.Id, value.Id, StringComparison.Ordinal))
                return;
            selectedType = value;
            OnPropertyChanged();
            ApplyType(value.Id);
        }
    }

    public ObservableCollection<RuleFieldEditorViewModel> Fields { get; } = [];

    public IRelayCommand MoveUpCommand { get; }

    public IRelayCommand MoveDownCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    public void NotifyMoveStateChanged()
    {
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    private void RefreshFromNode()
    {
        var typeId = EventRuleJson.ReadString(node, "type");
        selectedType = TypeOptions.FirstOrDefault(choice =>
            string.Equals(choice.Id, typeId, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedType));
        Fields.Clear();
        var definition = EffectCatalogue.Find(typeId);
        if (definition is null)
            return;
        foreach (var field in definition.Properties)
            Fields.Add(new RuleFieldEditorViewModel(node, field, referenceResolver, onChanged));
    }

    private void ApplyType(string typeId)
    {
        EventRuleJson.ClearProperties(node);
        node.Add("type", ContentJsonScalar.FromString(typeId));
        var definition = EffectCatalogue.Find(typeId);
        if (definition is not null)
        {
            foreach (var field in definition.Properties)
            {
                node.Add(
                    field.Name,
                    ContentJsonScalar.FromString(
                        field.ReferenceKind == ContentReferenceKind.None
                            ? string.Empty
                            : referenceResolver(field.ReferenceKind).FirstOrDefault()?.Id ?? string.Empty));
            }
        }
        RefreshFromNode();
        onChanged();
    }
}
