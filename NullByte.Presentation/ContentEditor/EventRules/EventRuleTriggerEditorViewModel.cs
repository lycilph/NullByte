using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>One trigger event entry with catalogue-driven filters.</summary>
public sealed class EventRuleTriggerEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject node;
    private readonly Action onChanged;
    private readonly Action<EventRuleTriggerEditorViewModel> removeRequested;
    private readonly Func<bool> canRemove;
    private RuleChoice? selectedEvent;

    public EventRuleTriggerEditorViewModel(
        ContentJsonObject node,
        Action onChanged,
        Action<EventRuleTriggerEditorViewModel> removeRequested,
        Func<bool> canRemove)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(removeRequested);
        ArgumentNullException.ThrowIfNull(canRemove);

        this.node = node;
        this.onChanged = onChanged;
        this.removeRequested = removeRequested;
        this.canRemove = canRemove;
        EventOptions = EventCatalogue.Events
            .Select(definition => new RuleChoice(definition.Id, $"{definition.DisplayName} ({definition.Id})"))
            .ToArray();
        AddFilterCommand = new RelayCommand(AddFilter, () => CanAddFilter);
        RemoveCommand = new RelayCommand(() => this.removeRequested(this), () => this.canRemove());
        RefreshFromNode();
    }

    public ContentJsonObject Node => node;

    public IReadOnlyList<RuleChoice> EventOptions { get; }

    public RuleChoice? SelectedEvent
    {
        get => selectedEvent;
        set
        {
            if (value is null || string.Equals(selectedEvent?.Id, value.Id, StringComparison.Ordinal))
                return;
            selectedEvent = value;
            OnPropertyChanged();
            node.Set("event", ContentJsonScalar.FromString(value.Id));
            node.Remove("filters");
            Filters.Clear();
            OnPropertyChanged(nameof(CanAddFilter));
            AddFilterCommand.NotifyCanExecuteChanged();
            onChanged();
        }
    }

    public EventTypeDefinition? EventDefinition =>
        selectedEvent is null ? null : EventCatalogue.FindEvent(selectedEvent.Id);

    public bool CanAddFilter => EventDefinition?.Properties.Length > 0;

    public ObservableCollection<EventRuleFilterEditorViewModel> Filters { get; } = [];

    public IRelayCommand AddFilterCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    public void NotifyRemoveState() => RemoveCommand.NotifyCanExecuteChanged();

    private void RefreshFromNode()
    {
        var eventId = EventRuleJson.ReadString(node, "event");
        selectedEvent = EventOptions.FirstOrDefault(choice =>
            string.Equals(choice.Id, eventId, StringComparison.Ordinal));
        OnPropertyChanged(nameof(SelectedEvent));
        Filters.Clear();
        if (node.Get("filters") is ContentJsonArray array)
        {
            foreach (var item in array.Items)
            {
                if (item.Value is ContentJsonObject filterObject)
                {
                    Filters.Add(new EventRuleFilterEditorViewModel(
                        filterObject,
                        EventDefinition,
                        onChanged,
                        RemoveFilter));
                }
            }
        }
        OnPropertyChanged(nameof(EventDefinition));
        OnPropertyChanged(nameof(CanAddFilter));
        AddFilterCommand.NotifyCanExecuteChanged();
    }

    private void AddFilter()
    {
        var definition = EventDefinition;
        if (definition is null || definition.Properties.Length == 0)
            return;
        var filters = EnsureFiltersArray();
        var filterObject = EventRuleFilterEditorViewModel.CreateDefaultFilterObject(definition.Properties[0]);
        filters.Add(filterObject);
        Filters.Add(new EventRuleFilterEditorViewModel(
            filterObject,
            definition,
            onChanged,
            RemoveFilter));
        onChanged();
    }

    private void RemoveFilter(EventRuleFilterEditorViewModel filter)
    {
        var filtersNode = node.Get("filters") as ContentJsonArray;
        if (filtersNode is null)
            return;
        var index = IndexOfNode(filtersNode, filter.Node);
        if (index < 0)
            return;
        filtersNode.RemoveAt(index);
        Filters.Remove(filter);
        onChanged();
    }

    private ContentJsonArray EnsureFiltersArray()
    {
        if (node.Get("filters") is ContentJsonArray existing)
            return existing;
        var created = new ContentJsonArray();
        node.Set("filters", created);
        return created;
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
