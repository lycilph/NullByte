using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>Catalogue-driven editor for one event trigger filter.</summary>
public sealed class EventRuleFilterEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject filter;
    private readonly Action onChanged;
    private readonly Action<EventRuleFilterEditorViewModel> removeRequested;
    private EventTypeDefinition? eventDefinition;
    private EventPropertyDefinition? propertyDefinition;
    private IReadOnlyList<RuleChoice> propertyOptions = [];
    private IReadOnlyList<RuleChoice> operatorOptions = [];
    private IReadOnlyList<RuleChoice> comparisonOptions = [];
    private IReadOnlyList<string> valueOptions = [];
    private RuleChoice? selectedProperty;
    private RuleChoice? selectedOperator;
    private RuleChoice? selectedComparison;
    private bool isMembership;
    private bool canEditComparison;
    private string valueText = string.Empty;
    private string valuesText = string.Empty;
    private string? error;

    public EventRuleFilterEditorViewModel(
        ContentJsonObject filter,
        EventTypeDefinition? eventDefinition,
        Action onChanged,
        Action<EventRuleFilterEditorViewModel> removeRequested)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(removeRequested);

        this.filter = filter;
        this.eventDefinition = eventDefinition;
        this.onChanged = onChanged;
        this.removeRequested = removeRequested;
        RemoveCommand = new RelayCommand(() => this.removeRequested(this));
        RefreshFromNode(rebuildPropertyOptions: true, preservePresentation: false);
    }

    public ContentJsonObject Node => filter;

    public IReadOnlyList<RuleChoice> PropertyOptions
    {
        get => propertyOptions;
        private set => SetProperty(ref propertyOptions, value);
    }

    public IReadOnlyList<RuleChoice> OperatorOptions
    {
        get => operatorOptions;
        private set => SetProperty(ref operatorOptions, value);
    }

    public IReadOnlyList<RuleChoice> ComparisonOptions
    {
        get => comparisonOptions;
        private set => SetProperty(ref comparisonOptions, value);
    }

    public IReadOnlyList<string> ValueOptions
    {
        get => valueOptions;
        private set
        {
            if (SetProperty(ref valueOptions, value))
                OnPropertyChanged(nameof(HasValueOptions));
        }
    }

    public bool HasValueOptions => ValueOptions.Count > 0;

    public RuleChoice? SelectedProperty
    {
        get => selectedProperty;
        set
        {
            if (value is null || string.Equals(selectedProperty?.Id, value.Id, StringComparison.Ordinal))
                return;
            selectedProperty = value;
            OnPropertyChanged();
            ApplyProperty(value.Id);
        }
    }

    public RuleChoice? SelectedOperator
    {
        get => selectedOperator;
        set
        {
            if (value is null || string.Equals(selectedOperator?.Id, value.Id, StringComparison.Ordinal))
                return;
            var wasMembership = IsMembership;
            selectedOperator = value;
            filter.Set("operator", ContentJsonScalar.FromString(value.Id));
            OnPropertyChanged();
            IsMembership = value.Id == "in";
            if (wasMembership != IsMembership)
                ConvertValueShape(IsMembership);
            RefreshValuePresentation();
            Error = null;
            onChanged();
        }
    }

    public RuleChoice? SelectedComparison
    {
        get => selectedComparison;
        set
        {
            if (value is null || string.Equals(selectedComparison?.Id, value.Id, StringComparison.Ordinal))
                return;
            selectedComparison = value;
            OnPropertyChanged();
            if (value.Id.Length == 0)
                filter.Remove("comparison");
            else
                filter.Set("comparison", ContentJsonScalar.FromString(value.Id));
            onChanged();
        }
    }

    public bool IsMembership
    {
        get => isMembership;
        private set
        {
            if (SetProperty(ref isMembership, value))
                OnPropertyChanged(nameof(IsScalarValue));
        }
    }

    public bool IsScalarValue => !IsMembership;

    public bool CanEditComparison
    {
        get => canEditComparison;
        private set => SetProperty(ref canEditComparison, value);
    }

    public string ValueText
    {
        get => valueText;
        set
        {
            var incoming = value ?? string.Empty;
            if (string.Equals(valueText, incoming, StringComparison.Ordinal))
                return;
            if (propertyDefinition is null || IsMembership)
            {
                valueText = incoming;
                OnPropertyChanged();
                return;
            }
            if (!EventRuleJson.TryParseScalar(
                    propertyDefinition.Type,
                    AllowedValueList(),
                    incoming,
                    out var node,
                    out var parseError))
            {
                valueText = incoming;
                Error = parseError;
                OnPropertyChanged();
                return;
            }

            filter.Remove("values");
            filter.Set("value", node);
            valueText = EventRuleJson.FormatScalarText(node);
            Error = null;
            OnPropertyChanged();
            onChanged();
        }
    }

    public string ValuesText
    {
        get => valuesText;
        set
        {
            var incoming = value ?? string.Empty;
            if (string.Equals(valuesText, incoming, StringComparison.Ordinal))
                return;
            if (propertyDefinition is null || !IsMembership)
            {
                valuesText = incoming;
                OnPropertyChanged();
                return;
            }

            var parts = incoming.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                valuesText = incoming;
                Error = "Enter at least one value.";
                OnPropertyChanged();
                return;
            }

            var values = new ContentJsonArray();
            foreach (var part in parts)
            {
                if (!EventRuleJson.TryParseScalar(
                        propertyDefinition.Type,
                        AllowedValueList(),
                        part,
                        out var node,
                        out var parseError))
                {
                    valuesText = incoming;
                    Error = parseError;
                    OnPropertyChanged();
                    return;
                }
                values.Add(node);
            }

            filter.Remove("value");
            filter.Set("values", values);
            valuesText = incoming;
            Error = null;
            OnPropertyChanged();
            onChanged();
        }
    }

    public string? Error
    {
        get => error;
        private set => SetProperty(ref error, value);
    }

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public IRelayCommand RemoveCommand { get; }

    internal void SetEventDefinition(EventTypeDefinition? definition)
    {
        eventDefinition = definition;
        RefreshFromNode(rebuildPropertyOptions: true, preservePresentation: false);
    }

    internal static ContentJsonObject CreateDefaultFilterObject(EventPropertyDefinition property)
    {
        var node = new ContentJsonObject();
        node.Add("property", ContentJsonScalar.FromString(property.Name));
        var @operator = property.Operators.Contains(RuleFilterOperator.Equals)
            ? RuleFilterOperator.Equals
            : property.Operators[0];
        node.Add("operator", ContentJsonScalar.FromString(EventRuleJson.Identifier(@operator)));
        node.Add("value", CreateDefaultValueNode(property));
        return node;
    }

    internal static ContentJsonNode CreateDefaultValueNode(EventPropertyDefinition property)
    {
        return property.Type switch
        {
            RuleFieldType.Boolean => ContentJsonScalar.FromBoolean(false),
            RuleFieldType.Integer or RuleFieldType.Number => ContentJsonScalar.FromNumber(0),
            _ => ContentJsonScalar.FromString(
                property.AllowedValues.IsDefaultOrEmpty ? string.Empty : property.AllowedValues[0])
        };
    }

    private void ApplyProperty(string propertyName)
    {
        if (eventDefinition is null)
            return;
        var property = eventDefinition.Properties.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, propertyName, StringComparison.Ordinal));
        if (property is null)
            return;

        filter.Remove("comparison");
        filter.Remove("value");
        filter.Remove("values");
        filter.Set("property", ContentJsonScalar.FromString(property.Name));
        var @operator = property.Operators.Contains(RuleFilterOperator.Equals)
            ? RuleFilterOperator.Equals
            : property.Operators[0];
        filter.Set("operator", ContentJsonScalar.FromString(EventRuleJson.Identifier(@operator)));
        filter.Set("value", CreateDefaultValueNode(property));
        RefreshFromNode(rebuildPropertyOptions: false, preservePresentation: false);
        Error = null;
        onChanged();
    }

    private void ConvertValueShape(bool toMembership)
    {
        if (toMembership)
        {
            var values = new ContentJsonArray();
            var existing = filter.Get("value");
            values.Add(existing?.Clone() ?? (propertyDefinition is null
                ? ContentJsonScalar.FromString(string.Empty)
                : CreateDefaultValueNode(propertyDefinition)));
            filter.Remove("value");
            filter.Set("values", values);
        }
        else
        {
            var value = filter.Get("values") is ContentJsonArray array && array.Items.Count > 0
                ? array.Items[0].Value.Clone()
                : propertyDefinition is null
                    ? ContentJsonScalar.FromString(string.Empty)
                    : CreateDefaultValueNode(propertyDefinition);
            filter.Remove("values");
            filter.Set("value", value);
        }
    }

    private void RefreshFromNode(bool rebuildPropertyOptions, bool preservePresentation)
    {
        if (rebuildPropertyOptions)
        {
            PropertyOptions = eventDefinition?.Properties
                .Select(property => new RuleChoice(property.Name, $"{property.DisplayName} ({property.Name})"))
                .ToArray() ?? [];
        }

        var propertyId = EventRuleJson.ReadString(filter, "property");
        propertyDefinition = eventDefinition?.Properties.FirstOrDefault(property =>
            string.Equals(property.Name, propertyId, StringComparison.Ordinal));
        selectedProperty = PropertyOptions.FirstOrDefault(choice =>
            string.Equals(choice.Id, propertyId, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedProperty));

        OperatorOptions = propertyDefinition?.Operators
            .Select(operatorId => new RuleChoice(
                EventRuleJson.Identifier(operatorId),
                EventRuleJson.Identifier(operatorId)))
            .ToArray() ?? [];
        var operatorText = EventRuleJson.ReadString(filter, "operator");
        selectedOperator = OperatorOptions.FirstOrDefault(choice =>
            string.Equals(choice.Id, operatorText, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedOperator));
        IsMembership = operatorText == "in";

        if (propertyDefinition is { AllowsStringComparison: true, Type: RuleFieldType.String })
        {
            canEditComparison = true;
            ComparisonOptions =
            [
                new RuleChoice(string.Empty, "default (ordinal)"),
                new RuleChoice("ordinal", "ordinal"),
                new RuleChoice("ordinalIgnoreCase", "ordinalIgnoreCase")
            ];
            var comparisonText = EventRuleJson.ReadString(filter, "comparison") ?? string.Empty;
            selectedComparison = ComparisonOptions.FirstOrDefault(choice =>
                string.Equals(choice.Id, comparisonText, StringComparison.Ordinal))
                ?? ComparisonOptions[0];
        }
        else
        {
            canEditComparison = false;
            ComparisonOptions = [];
            selectedComparison = null;
        }
        OnPropertyChanged(nameof(CanEditComparison));
        OnPropertyChanged(nameof(ComparisonOptions));
        OnPropertyChanged(nameof(SelectedComparison));

        ValueOptions = propertyDefinition is null
            ? []
            : propertyDefinition.Type == RuleFieldType.Boolean
                ? ["true", "false"]
                : propertyDefinition.AllowedValues.IsDefaultOrEmpty
                    ? []
                    : [.. propertyDefinition.AllowedValues];
        OnPropertyChanged(nameof(ValueOptions));
        RefreshValuePresentation();
    }

    private void RefreshValuePresentation()
    {
        if (IsMembership)
        {
            valuesText = filter.Get("values") is ContentJsonArray array
                ? string.Join(", ", array.Items.Select(item => EventRuleJson.FormatScalarText(item.Value)))
                : string.Empty;
            valueText = string.Empty;
        }
        else
        {
            valueText = EventRuleJson.FormatScalarText(filter.Get("value"));
            valuesText = string.Empty;
        }
        OnPropertyChanged(nameof(ValueText));
        OnPropertyChanged(nameof(ValuesText));
        OnPropertyChanged(nameof(IsMembership));
        OnPropertyChanged(nameof(IsScalarValue));
    }

    private IReadOnlyList<string> AllowedValueList() =>
        propertyDefinition?.AllowedValues.IsDefaultOrEmpty == false
            ? propertyDefinition.AllowedValues
            : [];
}
