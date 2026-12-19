using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content.Conditions;
using NullByte.Content.Narrative;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using NullByte.Infrastructure.ContentEditing;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>Edits Systems and Milestones in the shared progression working copy.</summary>
public sealed partial class ProgressionCatalogDetailViewModel : ObservableObject
{
    private readonly IContentSessionService? session;
    private readonly Action refresh;
    private readonly Action<string, string> navigate;
    private bool loading;
    private string selectedId = string.Empty;

    [ObservableProperty] private bool isSystemSelected;
    [ObservableProperty] private bool isMilestoneSelected;
    [ObservableProperty] private string id = string.Empty;
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private string description = string.Empty;
    [ObservableProperty] private string factId = string.Empty;
    [ObservableProperty] private string narrativeEventId = string.Empty;
    [ObservableProperty] private string validationMessage = string.Empty;

    public ObservableCollection<CapabilityGrantOptionViewModel> CapabilityOptions { get; } = [];
    public ObservableCollection<FactPayloadFilterViewModel> Filters { get; } = [];
    public ObservableCollection<CatalogReferenceViewModel> RelatedItems { get; } = [];
    public ObservableCollection<string> AvailableFacts { get; } = [];
    public ObservableCollection<string> AvailableFactFields { get; } = [];
    public ObservableCollection<string> AvailableNarrativeEvents { get; } = [];
    public bool HasRelatedItems => RelatedItems.Count > 0;
    public bool CanClone => IsSystemSelected || IsMilestoneSelected;
    public string CloneButtonText => IsSystemSelected ? "Clone system" : "Clone milestone";

    public ProgressionCatalogDetailViewModel(
        IContentSessionService? session,
        Action refresh,
        Action<string, string> navigate)
    {
        this.session = session;
        this.refresh = refresh;
        this.navigate = navigate;
    }

    public void Select(CatalogRow? row)
    {
        loading = true;
        try
        {
            IsSystemSelected = false;
            IsMilestoneSelected = false;
            CapabilityOptions.Clear();
            Filters.Clear();
            RelatedItems.Clear();
            AvailableFacts.Clear();
            AvailableFactFields.Clear();
            AvailableNarrativeEvents.Clear();
            ValidationMessage = string.Empty;

            if (GetProgression() is not { } progression || row is null)
                return;

            foreach (var fact in session?.FactVocabulary ?? [])
                AvailableFacts.Add(fact.Id);
            AvailableNarrativeEvents.Add(string.Empty);
            if (session?.WorkingCopy.Files.GetValueOrDefault("narrativeEvents")?.CurrentDefinition
                is NarrativeEventContentDefinition narrative)
            {
                foreach (var item in narrative.Events ?? [])
                    if (item is not null)
                        AvailableNarrativeEvents.Add(item.Id);
            }

            var system = (progression.Systems ?? []).FirstOrDefault(item =>
                item is not null && row.Kind == "System" &&
                item.Id.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (system is not null)
            {
                selectedId = system.Id;
                IsSystemSelected = true;
                Id = system.Id;
                Name = system.Name;
                Description = system.Description;
                foreach (var capability in progression.Capabilities ?? [])
                {
                    if (capability is null) continue;
                    CapabilityOptions.Add(new CapabilityGrantOptionViewModel(
                        capability.Id,
                        capability.Name,
                        system.CapabilityIds?.Contains(capability.Id, StringComparer.OrdinalIgnoreCase) == true,
                        Update));
                }
                AddSystemReferences(progression, system);
                return;
            }

            var milestone = (progression.Milestones ?? []).FirstOrDefault(item =>
                item is not null && row.Kind == "Milestone" &&
                item.Id.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (milestone is not null)
            {
                selectedId = milestone.Id;
                IsMilestoneSelected = true;
                Id = milestone.Id;
                Name = milestone.Name;
                Description = milestone.Description;
                FactId = milestone.FactId;
                NarrativeEventId = milestone.NarrativeEventId ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(NarrativeEventId)
                    && !AvailableNarrativeEvents.Contains(NarrativeEventId, StringComparer.Ordinal))
                    AvailableNarrativeEvents.Add(NarrativeEventId);
                RefreshFactFields();
                var fields = GetSelectedFactFields();
                foreach (var filter in milestone.Filters ?? [])
                    if (filter is not null)
                        Filters.Add(new FactPayloadFilterViewModel(filter, fields, Update, RemoveFilter));
                foreach (var capability in progression.Capabilities ?? [])
                {
                    if (capability is null) continue;
                    CapabilityOptions.Add(new CapabilityGrantOptionViewModel(
                        capability.Id,
                        capability.Name,
                        milestone.GrantedCapabilityIds?.Contains(capability.Id, StringComparer.OrdinalIgnoreCase) == true,
                        Update));
                }
                AddMilestoneReferences(progression, milestone);
            }
        }
        finally
        {
            loading = false;
            OnPropertyChanged(nameof(HasRelatedItems));
            OnPropertyChanged(nameof(CanClone));
            OnPropertyChanged(nameof(CloneButtonText));
            CloneAsNewCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnIdChanged(string value) => Update();
    partial void OnNameChanged(string value) => Update();
    partial void OnDescriptionChanged(string value) => Update();
    partial void OnFactIdChanged(string value)
    {
        if (!loading)
        {
            RefreshFactFields();
            Update();
        }
    }
    partial void OnNarrativeEventIdChanged(string value) => Update();

    [RelayCommand(CanExecute = nameof(CanClone))]
    private void CloneAsNew()
    {
        if (GetProgression() is not { } progression)
            return;

        var cloneId = UniqueId(selectedId + "-copy", progression);
        if (IsSystemSelected)
        {
            var source = progression.Systems?.FirstOrDefault(item => item?.Id == selectedId);
            if (source is null) return;
            var clone = source with { Id = cloneId, Name = source.Name + " copy" };
            Replace(progression with { Systems = [.. progression.Systems ?? [], clone] }, cloneId);
        }
        else if (IsMilestoneSelected)
        {
            var source = progression.Milestones?.FirstOrDefault(item => item?.Id == selectedId);
            if (source is null) return;
            var clone = source with { Id = cloneId, Name = source.Name + " copy" };
            Replace(progression with { Milestones = [.. progression.Milestones ?? [], clone] }, cloneId);
        }
    }

    [RelayCommand]
    private void AddFilter()
    {
        Filters.Add(new FactPayloadFilterViewModel(
            new FactPayloadFilterDefinition(),
            GetSelectedFactFields(),
            Update,
            RemoveFilter));
        Update();
    }

    private void RemoveFilter(FactPayloadFilterViewModel filter)
    {
        Filters.Remove(filter);
        Update();
    }

    private void RefreshFactFields()
    {
        AvailableFactFields.Clear();
        foreach (var field in GetSelectedFactFields().Keys.Order(StringComparer.OrdinalIgnoreCase))
            AvailableFactFields.Add(field);
        foreach (var filter in Filters)
            filter.SetAvailableFields(GetSelectedFactFields());
    }

    private IReadOnlyDictionary<string, string> GetSelectedFactFields() =>
        session?.FactVocabulary.FirstOrDefault(item => item.Id == FactId)?.PayloadFields
        ?? new Dictionary<string, string>();

    private void Update()
    {
        if (loading || GetProgression() is not { } progression)
            return;
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name))
        {
            ValidationMessage = "ID and name are required.";
            return;
        }

        if (IsSystemSelected)
        {
            var index = (progression.Systems ?? []).ToList().FindIndex(item => item?.Id == selectedId);
            if (index < 0) return;
            var updated = progression.Systems![index]! with
            {
                Id = Id.Trim(),
                Name = Name.Trim(),
                Description = Description,
                CapabilityIds = CapabilityOptions.Where(option => option.IsSelected)
                    .Select(option => (string?)option.Id).ToArray()
            };
            var items = progression.Systems.ToArray();
            items[index] = updated;
            selectedId = updated.Id;
            Replace(progression with { Systems = items }, selectedId);
        }
        else if (IsMilestoneSelected)
        {
            if (string.IsNullOrWhiteSpace(FactId))
            {
                ValidationMessage = "Select a gameplay fact.";
                return;
            }
            var index = (progression.Milestones ?? []).ToList().FindIndex(item => item?.Id == selectedId);
            if (index < 0) return;
            var updated = progression.Milestones![index]! with
            {
                Id = Id.Trim(),
                Name = Name.Trim(),
                Description = Description,
                FactId = FactId,
                Filters = Filters.Select(filter => (FactPayloadFilterDefinition?)filter.Build()).ToArray(),
                GrantedCapabilityIds = CapabilityOptions.Where(option => option.IsSelected)
                    .Select(option => (string?)option.Id).ToArray(),
                NarrativeEventId = string.IsNullOrWhiteSpace(NarrativeEventId) ? null : NarrativeEventId
            };
            var items = progression.Milestones.ToArray();
            items[index] = updated;
            selectedId = updated.Id;
            Replace(progression with { Milestones = items }, selectedId);
        }

        ValidationMessage = string.Empty;
        refresh();
    }

    private void AddSystemReferences(ProgressionContentDefinition progression, SystemDefinition system)
    {
        var capabilityIds = (system.CapabilityIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var capabilityId in capabilityIds)
        {
            var capability = (progression.Capabilities ?? []).FirstOrDefault(item => item?.Id == capabilityId);
            RelatedItems.Add(new CatalogReferenceViewModel(
                "Capabilities", capabilityId, capability?.Name ?? capabilityId, "Included capability", navigate));
        }
        foreach (var program in progression.Programs ?? [])
            if (program?.GrantedCapabilityIds?.Any(id => id is not null && capabilityIds.Contains(id)) == true)
                RelatedItems.Add(new CatalogReferenceViewModel("Programs", program.Id, program.Name, "Grants a system capability", navigate));
        foreach (var milestone in progression.Milestones ?? [])
            if (milestone?.GrantedCapabilityIds?.Any(id => id is not null && capabilityIds.Contains(id)) == true)
                RelatedItems.Add(new CatalogReferenceViewModel("Milestones", milestone.Id, milestone.Name, "Grants a system capability", navigate));
    }

    private void AddMilestoneReferences(ProgressionContentDefinition progression, MilestoneDefinition milestone)
    {
        foreach (var capabilityId in milestone.GrantedCapabilityIds ?? [])
        {
            if (string.IsNullOrWhiteSpace(capabilityId)) continue;
            var capability = (progression.Capabilities ?? []).FirstOrDefault(item => item?.Id == capabilityId);
            RelatedItems.Add(new CatalogReferenceViewModel(
                "Capabilities", capabilityId, capability?.Name ?? capabilityId, "Granted capability", navigate));
        }

        if (!string.IsNullOrWhiteSpace(milestone.NarrativeEventId))
            RelatedItems.Add(new CatalogReferenceViewModel(
                "Events", milestone.NarrativeEventId, milestone.NarrativeEventId, "Narrative event", navigate));

        var granted = (milestone.GrantedCapabilityIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var system in progression.Systems ?? [])
            if (system?.CapabilityIds?.Any(id => id is not null && granted.Contains(id)) == true)
                RelatedItems.Add(new CatalogReferenceViewModel("Systems", system.Id, system.Name, "Contains a granted capability", navigate));
        foreach (var program in progression.Programs ?? [])
            if (program?.GrantedCapabilityIds?.Any(id => id is not null && granted.Contains(id)) == true)
                RelatedItems.Add(new CatalogReferenceViewModel("Programs", program.Id, program.Name, "Also grants a capability", navigate));
    }

    private ProgressionContentDefinition? GetProgression() =>
        session?.WorkingCopy.Files.GetValueOrDefault("progression")?.CurrentDefinition as ProgressionContentDefinition;

    private void Replace(ProgressionContentDefinition definition, string itemId)
    {
        session!.WorkingCopy.GetFile("progression").ReplaceDefinition(definition, itemId);
        refresh();
    }

    private static string UniqueId(string basis, ProgressionContentDefinition progression)
    {
        var ids = (progression.Capabilities ?? []).Where(item => item is not null).Select(item => item!.Id)
            .Concat((progression.Programs ?? []).Where(item => item is not null).Select(item => item!.Id))
            .Concat((progression.Systems ?? []).Where(item => item is not null).Select(item => item!.Id))
            .Concat((progression.Milestones ?? []).Where(item => item is not null).Select(item => item!.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidate = basis;
        for (var suffix = 2; ids.Contains(candidate); suffix++)
            candidate = basis + "-" + suffix;
        return candidate;
    }
}

/// <summary>Editable milestone fact-payload filter, constrained by the selected fact's schema.</summary>
public sealed partial class FactPayloadFilterViewModel : ObservableObject
{
    private readonly Action changed;
    private readonly Action<FactPayloadFilterViewModel> remove;
    private IReadOnlyDictionary<string, string> payloadFields;

    [ObservableProperty] private string field = string.Empty;
    [ObservableProperty] private string filterOperator = "equals";
    [ObservableProperty] private string valueText = string.Empty;

    public ObservableCollection<string> AvailableFields { get; } = [];
    public IReadOnlyList<string> Operators
    {
        get
        {
            IReadOnlyList<string> allowed = payloadFields.GetValueOrDefault(Field) switch
            {
                "stringArray" => ["contains"],
                "integer" or "decimal" or "number" => ["equals", "notEquals", "greaterThan", "lessThan"],
                "string" or "nullableString" or "guid" or "boolean" => ["equals", "notEquals"],
                _ => []
            };
            return string.IsNullOrWhiteSpace(FilterOperator) || allowed.Contains(FilterOperator, StringComparer.OrdinalIgnoreCase)
                ? allowed
                : [.. allowed, FilterOperator];
        }
    }
    public IRelayCommand RemoveCommand { get; }

    public FactPayloadFilterViewModel(
        FactPayloadFilterDefinition definition,
        IReadOnlyDictionary<string, string> payloadFields,
        Action changed,
        Action<FactPayloadFilterViewModel> remove)
    {
        this.changed = changed;
        this.remove = remove;
        this.payloadFields = payloadFields;
        RemoveCommand = new RelayCommand(() => this.remove(this));
        SetAvailableFields(payloadFields);
        field = definition.Field;
        filterOperator = definition.Operator;
        valueText = definition.Value.ValueKind switch
        {
            JsonValueKind.String => definition.Value.GetString() ?? string.Empty,
            JsonValueKind.Undefined or JsonValueKind.Null => string.Empty,
            _ => definition.Value.GetRawText()
        };
    }

    partial void OnFieldChanged(string value)
    {
        OnPropertyChanged(nameof(Operators));
        changed();
    }
    partial void OnFilterOperatorChanged(string value) => changed();
    partial void OnValueTextChanged(string value) => changed();

    public void SetAvailableFields(IReadOnlyDictionary<string, string> fields)
    {
        payloadFields = fields;
        AvailableFields.Clear();
        foreach (var item in fields.Keys.Order(StringComparer.OrdinalIgnoreCase))
            AvailableFields.Add(item);
    }

    public FactPayloadFilterDefinition Build()
    {
        var fieldType = payloadFields.GetValueOrDefault(Field, string.Empty);
        var json = fieldType switch
        {
            "string" or "nullableString" or "guid" or "stringArray" => JsonSerializer.Serialize(ValueText),
            "boolean" => bool.TryParse(ValueText, out var boolean) ? (boolean ? "true" : "false") : "null",
            "integer" => long.TryParse(ValueText, out var integer) ? integer.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null",
            "decimal" => decimal.TryParse(ValueText, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var decimalValue)
                ? decimalValue.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null",
            "number" => double.TryParse(ValueText, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var number)
                ? number.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "null",
            _ => "null"
        };
        using var document = JsonDocument.Parse(json);
        return new FactPayloadFilterDefinition
        {
            Field = Field,
            Operator = FilterOperator,
            Value = document.RootElement.Clone()
        };
    }
}
