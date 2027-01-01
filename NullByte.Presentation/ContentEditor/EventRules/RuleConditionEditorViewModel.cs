using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>Recursive catalogue-driven condition editor over a backing condition object.</summary>
public sealed class RuleConditionEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject node;
    private readonly Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver;
    private readonly Action onChanged;
    private readonly Action<RuleConditionEditorViewModel>? removeRequested;
    private readonly Func<bool>? canRemove;
    private RuleChoice? selectedType;
    private RuleConditionEditorViewModel? singleCondition;
    private bool hasConditionList;
    private bool hasSingleCondition;
    private bool hasFields;

    public RuleConditionEditorViewModel(
        ContentJsonObject node,
        Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver,
        Action onChanged,
        Action<RuleConditionEditorViewModel>? removeRequested = null,
        Func<bool>? canRemove = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(referenceResolver);
        ArgumentNullException.ThrowIfNull(onChanged);

        this.node = node;
        this.referenceResolver = referenceResolver;
        this.onChanged = onChanged;
        this.removeRequested = removeRequested;
        this.canRemove = canRemove;
        TypeOptions = ConditionCatalogue.Conditions
            .Where(definition => definition.Contexts.Contains(ConditionContext.Rule))
            .Select(definition => new RuleChoice(definition.Id, definition.DisplayName))
            .ToArray();
        AddChildCommand = new RelayCommand(AddChild);
        RemoveCommand = new RelayCommand(
            () => removeRequested?.Invoke(this),
            () => canRemove?.Invoke() == true);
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

    public ObservableCollection<RuleConditionEditorViewModel> Children { get; } = [];

    public RuleConditionEditorViewModel? SingleCondition
    {
        get => singleCondition;
        private set => SetProperty(ref singleCondition, value);
    }

    public ObservableCollection<RuleFieldEditorViewModel> Fields { get; } = [];

    public bool HasConditionList
    {
        get => hasConditionList;
        private set => SetProperty(ref hasConditionList, value);
    }

    public bool HasSingleCondition
    {
        get => hasSingleCondition;
        private set => SetProperty(ref hasSingleCondition, value);
    }

    public bool HasFields
    {
        get => hasFields;
        private set => SetProperty(ref hasFields, value);
    }

    public bool CanRemove => canRemove?.Invoke() == true;

    public IRelayCommand AddChildCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    public void NotifyRemoveState()
    {
        OnPropertyChanged(nameof(CanRemove));
        RemoveCommand.NotifyCanExecuteChanged();
        foreach (var child in Children)
            child.NotifyRemoveState();
    }

    private void RefreshFromNode()
    {
        var typeId = EventRuleJson.ReadString(node, "type");
        selectedType = TypeOptions.FirstOrDefault(choice => string.Equals(choice.Id, typeId, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedType));

        Children.Clear();
        Fields.Clear();
        SingleCondition = null;
        var definition = ConditionCatalogue.Find(typeId);
        if (definition is null)
        {
            HasConditionList = false;
            HasSingleCondition = false;
            HasFields = false;
            return;
        }

        var listField = definition.Properties.FirstOrDefault(field => field.Type == RuleFieldType.ConditionList);
        var conditionField = definition.Properties.FirstOrDefault(field => field.Type == RuleFieldType.Condition);
        HasConditionList = listField is not null;
        HasSingleCondition = conditionField is not null;

        if (listField is not null)
        {
            if (node.Get(listField.Name) is ContentJsonArray array)
            {
                foreach (var item in array.Items)
                {
                    if (item.Value is ContentJsonObject childObject)
                    {
                        Children.Add(new RuleConditionEditorViewModel(
                            childObject,
                            referenceResolver,
                            onChanged,
                            RemoveChild,
                            () => Children.Count > 1));
                    }
                }
            }
        }

        if (conditionField is not null && node.Get(conditionField.Name) is ContentJsonObject conditionObject)
        {
            SingleCondition = new RuleConditionEditorViewModel(
                conditionObject,
                referenceResolver,
                onChanged);
        }

        foreach (var field in definition.Properties.Where(field =>
                     field.Type is not (RuleFieldType.Condition or RuleFieldType.ConditionList)))
        {
            Fields.Add(new RuleFieldEditorViewModel(node, field, referenceResolver, onChanged));
        }
        HasFields = Fields.Count > 0;
        NotifyRemoveState();
    }

    private void ApplyType(string typeId)
    {
        EventRuleJson.ClearProperties(node);
        node.Add("type", ContentJsonScalar.FromString(typeId));
        var definition = ConditionCatalogue.Find(typeId);
        if (definition is not null)
        {
            foreach (var field in definition.Properties)
            {
                switch (field.Type)
                {
                    case RuleFieldType.ConditionList:
                        var array = new ContentJsonArray();
                        array.Add(EventRuleJson.CreateDefaultConditionObject());
                        node.Add(field.Name, array);
                        break;
                    case RuleFieldType.Condition:
                        node.Add(field.Name, EventRuleJson.CreateDefaultConditionObject());
                        break;
                    case RuleFieldType.ContentReference:
                    case RuleFieldType.String:
                    default:
                        node.Add(field.Name, ContentJsonScalar.FromString(
                            field.Type == RuleFieldType.ContentReference
                                ? referenceResolver(field.ReferenceKind).FirstOrDefault()?.Id ?? string.Empty
                                : string.Empty));
                        break;
                }
            }
        }

        RefreshFromNode();
        onChanged();
    }

    private void AddChild()
    {
        var typeId = EventRuleJson.ReadString(node, "type");
        var definition = ConditionCatalogue.Find(typeId);
        var listField = definition?.Properties.FirstOrDefault(field => field.Type == RuleFieldType.ConditionList);
        if (listField is null)
            return;

        if (node.Get(listField.Name) is not ContentJsonArray array)
        {
            array = new ContentJsonArray();
            node.Set(listField.Name, array);
        }

        var childObject = EventRuleJson.CreateDefaultConditionObject();
        array.Add(childObject);
        Children.Add(new RuleConditionEditorViewModel(
            childObject,
            referenceResolver,
            onChanged,
            RemoveChild,
            () => Children.Count > 1));
        NotifyRemoveState();
        onChanged();
    }

    private void RemoveChild(RuleConditionEditorViewModel child)
    {
        if (Children.Count <= 1)
            return;
        var typeId = EventRuleJson.ReadString(node, "type");
        var definition = ConditionCatalogue.Find(typeId);
        var listField = definition?.Properties.FirstOrDefault(field => field.Type == RuleFieldType.ConditionList);
        if (listField is null || node.Get(listField.Name) is not ContentJsonArray array)
            return;
        var index = IndexOfNode(array, child.Node);
        if (index < 0)
            return;
        array.RemoveAt(index);
        Children.Remove(child);
        NotifyRemoveState();
        onChanged();
    }

    private static int IndexOfNode(ContentJsonArray array, ContentJsonNode node)
    {
        for (var index = 0; index < array.Items.Count; index++)
        {
            if (ReferenceEquals(array.Items[index].Value, node))
                return index;
        }
        return -1;
    }
}
