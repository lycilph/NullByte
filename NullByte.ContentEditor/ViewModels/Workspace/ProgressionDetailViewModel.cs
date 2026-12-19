using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content.Conditions;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>Edits Capabilities and Programs in the shared progression working copy.</summary>
public sealed partial class ProgressionDetailViewModel : ObservableObject
{
    private readonly IContentSessionService? session;
    private readonly Action refresh;
    private readonly Action<string, string> navigate;
    private bool loading;
    private string selectedId = string.Empty;

    [ObservableProperty] private bool isCapabilitySelected;
    [ObservableProperty] private bool isProgramSelected;
    [ObservableProperty] private string id = string.Empty;
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private string description = string.Empty;
    [ObservableProperty] private string price = "0";
    [ObservableProperty] private bool initiallyAvailable;
    [ObservableProperty] private string validationMessage = string.Empty;

    public ObservableCollection<CatalogReferenceViewModel> RelatedItems { get; } = [];
    public ObservableCollection<string> AvailableCapabilities { get; } = [];
    public ObservableCollection<string> AvailableMilestones { get; } = [];
    public ObservableCollection<string> AvailablePrograms { get; } = [];
    public ObservableCollection<CapabilityGrantOptionViewModel> CapabilityGrants { get; } = [];
    public ObservableCollection<ConditionNodeViewModel> Conditions { get; } = [];
    public bool HasRelatedItems => RelatedItems.Count > 0;
    public bool CanClone => IsCapabilitySelected || IsProgramSelected;
    public string CloneButtonText => IsCapabilitySelected ? "Clone capability" : "Clone program";

    public ProgressionDetailViewModel(IContentSessionService? session, Action refresh, Action<string, string> navigate)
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
            IsCapabilitySelected = false;
            IsProgramSelected = false;
            RelatedItems.Clear();
            Conditions.Clear();
            CapabilityGrants.Clear();
            ValidationMessage = string.Empty;
            if (session?.WorkingCopy.Files.GetValueOrDefault("progression")?.CurrentDefinition is not ProgressionContentDefinition progression || row is null)
                return;

            AvailableCapabilities.Clear();
            AvailableMilestones.Clear();
            AvailablePrograms.Clear();
            foreach (var item in progression.Capabilities ?? [])
                if (item is not null) AvailableCapabilities.Add(item.Id);
            foreach (var item in progression.Milestones ?? [])
                if (item is not null) AvailableMilestones.Add(item.Id);
            foreach (var item in progression.Programs ?? [])
                if (item is not null) AvailablePrograms.Add(item.Id);

            var capability = (progression.Capabilities ?? []).FirstOrDefault(item =>
                item is not null && row.Kind == "Capability" && item.Id.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (capability is not null)
            {
                selectedId = capability.Id;
                IsCapabilitySelected = true;
                Id = capability.Id;
                Name = capability.Name;
                Description = capability.Description;
                InitiallyAvailable = capability.InitiallyAvailable;
                AddCondition(capability.UnlockCondition);
                foreach (var program in progression.Programs ?? [])
                    if (program?.GrantedCapabilityIds?.Contains(capability.Id, StringComparer.OrdinalIgnoreCase) == true)
                        RelatedItems.Add(new CatalogReferenceViewModel("Programs", program.Id, program.Name, "Granted by program", navigate));
                foreach (var milestone in progression.Milestones ?? [])
                    if (milestone?.GrantedCapabilityIds?.Contains(capability.Id, StringComparer.OrdinalIgnoreCase) == true)
                        RelatedItems.Add(new CatalogReferenceViewModel("Milestones", milestone.Id, milestone.Name, "Granted by milestone", navigate));
                foreach (var system in progression.Systems ?? [])
                    if (system?.CapabilityIds?.Contains(capability.Id, StringComparer.OrdinalIgnoreCase) == true)
                        RelatedItems.Add(new CatalogReferenceViewModel("Systems", system.Id, system.Name, "Used by system", navigate));
                OnPropertyChanged(nameof(HasRelatedItems));
                return;
            }

            var programDefinition = (progression.Programs ?? []).FirstOrDefault(item =>
                item is not null && row.Kind == "Program" && item.Id.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (programDefinition is not null)
            {
                selectedId = programDefinition.Id;
                IsProgramSelected = true;
                Id = programDefinition.Id;
                Name = programDefinition.Name;
                Description = programDefinition.Description;
                Price = programDefinition.Price.ToString(CultureInfo.InvariantCulture);
                AddCondition(programDefinition.PurchaseCondition);
                foreach (var grantedCapability in progression.Capabilities ?? [])
                    if (grantedCapability is not null)
                        CapabilityGrants.Add(new CapabilityGrantOptionViewModel(
                            grantedCapability.Id,
                            grantedCapability.Name,
                            programDefinition.GrantedCapabilityIds?.Contains(grantedCapability.Id, StringComparer.OrdinalIgnoreCase) == true,
                            Update));
                foreach (var capabilityId in programDefinition.GrantedCapabilityIds ?? [])
                    if (!string.IsNullOrWhiteSpace(capabilityId))
                        RelatedItems.Add(new CatalogReferenceViewModel("Capabilities", capabilityId, capabilityId, "Granted capability", navigate));
                OnPropertyChanged(nameof(HasRelatedItems));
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
    partial void OnPriceChanged(string value) => Update();
    partial void OnInitiallyAvailableChanged(bool value) => Update();

    [RelayCommand(CanExecute = nameof(CanClone))]
    private void CloneAsNew()
    {
        if (GetProgression() is not { } progression)
            return;
        var cloneId = UniqueId(selectedId + "-copy", progression);
        if (IsCapabilitySelected)
        {
            var source = progression.Capabilities?.FirstOrDefault(item => item?.Id == selectedId);
            if (source is null) return;
            var clone = source with { Id = cloneId, Name = source.Name + " copy", InitiallyAvailable = false };
            Replace(progression with { Capabilities = [.. progression.Capabilities ?? [], clone] }, cloneId);
        }
        else if (IsProgramSelected)
        {
            var source = progression.Programs?.FirstOrDefault(item => item?.Id == selectedId);
            if (source is null) return;
            var clone = source with { Id = cloneId, Name = source.Name + " copy" };
            Replace(progression with { Programs = [.. (progression.Programs ?? []), clone] }, cloneId);
        }
    }

    [RelayCommand]
    private void AddCondition()
    {
        Conditions.Add(CreateConditionNode(new AllOfConditionDefinition(),
            node => { Conditions.Remove(node); Update(); }));
        Update();
    }

    private void AddCondition(ConditionDefinition? condition)
    {
        if (condition is not null)
            Conditions.Add(CreateConditionNode(condition,
                node => { Conditions.Remove(node); Update(); }));
    }

    private ConditionNodeViewModel CreateConditionNode(
        ConditionDefinition condition,
        Action<ConditionNodeViewModel>? remove = null) =>
        new(
            condition,
            Update,
            remove,
            allowCapabilityConditions: IsProgramSelected,
            availableCapabilities: AvailableCapabilities.ToArray(),
            availableMilestones: AvailableMilestones.ToArray(),
            availablePrograms: AvailablePrograms.ToArray());

    private void Update()
    {
        if (loading || GetProgression() is not { } progression)
            return;
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name))
        {
            ValidationMessage = "ID and name are required.";
            return;
        }

        if (IsCapabilitySelected)
        {
            var index = (progression.Capabilities ?? []).ToList().FindIndex(item => item?.Id == selectedId);
            if (index < 0) return;
            var updated = progression.Capabilities![index]! with
            {
                Id = Id.Trim(),
                Name = Name.Trim(),
                Description = Description,
                InitiallyAvailable = InitiallyAvailable,
                UnlockCondition = Conditions.FirstOrDefault()?.Build()
            };
            var items = progression.Capabilities.ToArray();
            items[index] = updated;
            selectedId = updated.Id;
            Replace(progression with { Capabilities = items }, selectedId);
        }
        else if (IsProgramSelected)
        {
            if (!decimal.TryParse(Price, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount < 0)
            {
                ValidationMessage = "Enter a non-negative price.";
                return;
            }
            var index = (progression.Programs ?? []).ToList().FindIndex(item => item?.Id == selectedId);
            if (index < 0) return;
            var updated = progression.Programs![index]! with
            {
                Id = Id.Trim(),
                Name = Name.Trim(),
                Description = Description,
                Price = amount,
                PurchaseCondition = Conditions.FirstOrDefault()?.Build(),
                GrantedCapabilityIds = CapabilityGrants.Where(option => option.IsSelected).Select(option => (string?)option.Id).ToArray()
            };
            var items = progression.Programs.ToArray();
            items[index] = updated;
            selectedId = updated.Id;
            Replace(progression with { Programs = items }, selectedId);
        }
        ValidationMessage = string.Empty;
        refresh();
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
        var ids = (progression.Capabilities ?? []).Where(x => x is not null).Select(x => x!.Id)
            .Concat((progression.Programs ?? []).Where(x => x is not null).Select(x => x!.Id))
            .Concat((progression.Systems ?? []).Where(x => x is not null).Select(x => x!.Id))
            .Concat((progression.Milestones ?? []).Where(x => x is not null).Select(x => x!.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidate = basis;
        for (var suffix = 2; ids.Contains(candidate); suffix++)
            candidate = basis + "-" + suffix;
        return candidate;
    }
}

/// <summary>Editable typed condition tree node; nested all/any/not nodes remain recursive.</summary>
public sealed partial class ConditionNodeViewModel : ObservableObject
{
    private readonly Action changed;
    private readonly Action<ConditionNodeViewModel>? remove;
    private readonly bool allowCapabilityConditions;
    private readonly IReadOnlyList<string> availableCapabilities;
    private readonly IReadOnlyList<string> availableMilestones;
    private readonly IReadOnlyList<string> availablePrograms;
    private bool loading;
    [ObservableProperty] private string type;
    [ObservableProperty] private string operand = string.Empty;

    public ObservableCollection<ConditionNodeViewModel> Children { get; } = [];
    public IReadOnlyList<string> Types { get; }
    public IRelayCommand RemoveCommand { get; }
    public bool CanAddChild => Type is "allOf" or "anyOf" || Type == "not" && Children.Count == 0;
    public bool UsesReferencePicker => Type is "capabilityAvailable" or "milestoneCompleted" or "programOwned";
    public bool RequiresOperand => UsesReferencePicker || Type is "discoveryRead" or "dialogueEntryCompleted" or "dialogueChoiceRecorded";
    public IReadOnlyList<string> OperandOptions => Type switch
    {
        "capabilityAvailable" => availableCapabilities,
        "milestoneCompleted" => availableMilestones,
        "programOwned" => availablePrograms,
        _ => []
    };

    public ConditionNodeViewModel(
        ConditionDefinition definition,
        Action changed,
        Action<ConditionNodeViewModel>? remove = null,
        bool allowCapabilityConditions = true,
        IReadOnlyList<string>? availableCapabilities = null,
        IReadOnlyList<string>? availableMilestones = null,
        IReadOnlyList<string>? availablePrograms = null)
    {
        this.changed = changed;
        this.remove = remove;
        this.allowCapabilityConditions = allowCapabilityConditions;
        this.availableCapabilities = availableCapabilities ?? [];
        this.availableMilestones = availableMilestones ?? [];
        this.availablePrograms = availablePrograms ?? [];
        RemoveCommand = new RelayCommand(() => this.remove?.Invoke(this));
        (type, operand) = definition switch
        {
            AllOfConditionDefinition => ("allOf", ""),
            AnyOfConditionDefinition => ("anyOf", ""),
            NotConditionDefinition => ("not", ""),
            CapabilityAvailableConditionDefinition x => ("capabilityAvailable", x.CapabilityId),
            MilestoneCompletedConditionDefinition x => ("milestoneCompleted", x.MilestoneId),
            ProgramOwnedConditionDefinition x => ("programOwned", x.ProgramId),
            DiscoveryReadConditionDefinition x => ("discoveryRead", x.DiscoveryId),
            DialogueEntryCompletedConditionDefinition x => ("dialogueEntryCompleted", x.EntryId),
            DialogueChoiceRecordedConditionDefinition x => ("dialogueChoiceRecorded", x.EntryId + "|" + x.ReplyId),
            _ => ("allOf", "")
        };
        var allowedTypes = allowCapabilityConditions
            ? new[] { "allOf", "anyOf", "not", "capabilityAvailable", "milestoneCompleted", "programOwned" }
            : new[] { "allOf", "anyOf", "not", "milestoneCompleted", "programOwned" };
        Types = allowedTypes.Contains(type, StringComparer.Ordinal)
            ? allowedTypes
            : [.. allowedTypes, type];

        loading = true;
        if (definition is AllOfConditionDefinition all)
            foreach (var child in all.Conditions ?? [])
                if (child is not null) Children.Add(CreateChild(child));
        if (definition is AnyOfConditionDefinition any)
            foreach (var child in any.Conditions ?? [])
                if (child is not null) Children.Add(CreateChild(child));
        if (definition is NotConditionDefinition not && not.Condition is not null)
            Children.Add(CreateChild(not.Condition));
        loading = false;
    }

    partial void OnTypeChanged(string value)
    {
        if (!loading)
        {
            if (value == "not")
            {
                while (Children.Count > 1)
                    Children.RemoveAt(Children.Count - 1);
            }
            else if (value is not "allOf" and not "anyOf")
            {
                Children.Clear();
            }

            OnPropertyChanged(nameof(CanAddChild));
            OnPropertyChanged(nameof(UsesReferencePicker));
            OnPropertyChanged(nameof(RequiresOperand));
            OnPropertyChanged(nameof(OperandOptions));
            AddChildCommand.NotifyCanExecuteChanged();
            changed();
        }
    }

    partial void OnOperandChanged(string value)
    {
        if (!loading)
            changed();
    }

    private ConditionNodeViewModel CreateChild(ConditionDefinition child) =>
        new(child, changed, RemoveNestedChild, allowCapabilityConditions,
            availableCapabilities, availableMilestones, availablePrograms);

    [RelayCommand(CanExecute = nameof(CanAddChild))]
    private void AddChild()
    {
        if (!CanAddChild)
            return;
        Children.Add(CreateChild(new AllOfConditionDefinition()));
        OnPropertyChanged(nameof(CanAddChild));
        AddChildCommand.NotifyCanExecuteChanged();
        changed();
    }

    private void RemoveNestedChild(ConditionNodeViewModel child)
    {
        Children.Remove(child);
        OnPropertyChanged(nameof(CanAddChild));
        AddChildCommand.NotifyCanExecuteChanged();
        changed();
    }

    [RelayCommand]
    private void RemoveChild(ConditionNodeViewModel? child)
    {
        if (child is not null)
            Children.Remove(child);
        OnPropertyChanged(nameof(CanAddChild));
        AddChildCommand.NotifyCanExecuteChanged();
        changed();
    }

    public ConditionDefinition Build()
    {
        var children = Children.Select(child => child.Build()).ToArray();
        return Type switch
        {
            "anyOf" => new AnyOfConditionDefinition { Conditions = children },
            "not" => new NotConditionDefinition { Condition = children.FirstOrDefault() },
            "capabilityAvailable" => new CapabilityAvailableConditionDefinition { CapabilityId = Operand },
            "milestoneCompleted" => new MilestoneCompletedConditionDefinition { MilestoneId = Operand },
            "programOwned" => new ProgramOwnedConditionDefinition { ProgramId = Operand },
            "discoveryRead" => new DiscoveryReadConditionDefinition { DiscoveryId = Operand },
            "dialogueEntryCompleted" => new DialogueEntryCompletedConditionDefinition { EntryId = Operand },
            "dialogueChoiceRecorded" => new DialogueChoiceRecordedConditionDefinition
            {
                EntryId = Operand.Split('|', 2)[0],
                ReplyId = Operand.Contains('|') ? Operand.Split('|', 2)[1] : ""
            },
            _ => new AllOfConditionDefinition { Conditions = children }
        };
    }
}


/// <summary>Selectable capability grant on a program.</summary>
public sealed partial class CapabilityGrantOptionViewModel : ObservableObject
{
    private readonly Action changed;
    public string Id { get; }
    public string Name { get; }
    [ObservableProperty] private bool isSelected;

    public CapabilityGrantOptionViewModel(string id, string name, bool isSelected, Action changed)
    {
        Id = id;
        Name = name;
        this.isSelected = isSelected;
        this.changed = changed;
    }

    partial void OnIsSelectedChanged(bool value) => changed();
}
