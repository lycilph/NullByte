using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.EventRules;

/// <summary>
/// Structured, catalogue-driven editor for one event rule over its shared backing JSON object.
/// </summary>
public sealed class EventRuleEditorViewModel : ObservableObject
{
    private readonly ContentJsonObject rule;
    private readonly Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver;
    private readonly Action onChanged;
    private readonly Func<bool> canMoveUp;
    private readonly Func<bool> canMoveDown;
    private readonly Action moveUp;
    private readonly Action moveDown;
    private string id;
    private bool milestone;
    private bool repeatable;
    private bool tutorialOnly;
    private RuleChoice? selectedLifetime;
    private RuleConditionEditorViewModel? requirements;
    private bool hasRequirements;
    private string? highlightedPath;

    public EventRuleEditorViewModel(
        ContentJsonObject rule,
        Func<ContentReferenceKind, IReadOnlyList<RuleChoice>> referenceResolver,
        Action onChanged,
        Func<bool> canMoveUp,
        Action moveUp,
        Func<bool> canMoveDown,
        Action moveDown)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(referenceResolver);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(canMoveUp);
        ArgumentNullException.ThrowIfNull(moveUp);
        ArgumentNullException.ThrowIfNull(canMoveDown);
        ArgumentNullException.ThrowIfNull(moveDown);

        this.rule = rule;
        this.referenceResolver = referenceResolver;
        this.onChanged = onChanged;
        this.canMoveUp = canMoveUp;
        this.canMoveDown = canMoveDown;
        this.moveUp = moveUp;
        this.moveDown = moveDown;

        LifetimeOptions = EventRuleJson.Choices<Lifetime>(
            (Lifetime.Run, "Run"),
            (Lifetime.Permanent, "Permanent"));
        MoveRuleUpCommand = new RelayCommand(moveUp, canMoveUp);
        MoveRuleDownCommand = new RelayCommand(moveDown, canMoveDown);
        AddTriggerCommand = new RelayCommand(AddTrigger);
        AddEffectCommand = new RelayCommand(AddEffect);

        id = EventRuleJson.ReadString(rule, "id") ?? string.Empty;
        milestone = EventRuleJson.ReadBoolean(rule, "milestone");
        repeatable = EventRuleJson.ReadBoolean(rule, "repeatable");
        tutorialOnly = EventRuleJson.ReadBoolean(rule, "tutorialOnly");
        var lifetimeId = EventRuleJson.ReadString(rule, "lifetime");
        selectedLifetime = LifetimeOptions.FirstOrDefault(choice =>
            string.Equals(choice.Id, lifetimeId, StringComparison.Ordinal));

        RefreshTriggers();
        RefreshRequirements();
        RefreshEffects();
    }

    public ContentJsonObject RuleNode => rule;

    public string? HighlightedPath
    {
        get => highlightedPath;
        set => SetProperty(ref highlightedPath, value);
    }

    public IReadOnlyList<RuleChoice> LifetimeOptions { get; }

    public string Id
    {
        get => id;
        set
        {
            var incoming = value ?? string.Empty;
            if (string.Equals(id, incoming, StringComparison.Ordinal))
                return;
            id = incoming;
            rule.Set("id", ContentJsonScalar.FromString(incoming));
            OnPropertyChanged();
            onChanged();
        }
    }

    public bool Milestone
    {
        get => milestone;
        set
        {
            if (!SetBoolean("milestone", ref milestone, value))
                return;
            OnPropertyChanged();
            onChanged();
        }
    }

    public bool Repeatable
    {
        get => repeatable;
        set
        {
            if (!SetBoolean("repeatable", ref repeatable, value))
                return;
            OnPropertyChanged();
            onChanged();
        }
    }

    public bool TutorialOnly
    {
        get => tutorialOnly;
        set
        {
            if (!SetBoolean("tutorialOnly", ref tutorialOnly, value))
                return;
            OnPropertyChanged();
            onChanged();
        }
    }

    public RuleChoice? SelectedLifetime
    {
        get => selectedLifetime;
        set
        {
            if (value is null || string.Equals(selectedLifetime?.Id, value.Id, StringComparison.Ordinal))
                return;
            selectedLifetime = value;
            rule.Set("lifetime", ContentJsonScalar.FromString(value.Id));
            OnPropertyChanged();
            onChanged();
        }
    }

    public ObservableCollection<EventRuleTriggerEditorViewModel> Triggers { get; } = [];

    public IRelayCommand AddTriggerCommand { get; }

    public bool HasRequirements
    {
        get => hasRequirements;
        set
        {
            if (hasRequirements == value)
                return;
            if (value)
            {
                var conditionNode = EventRuleJson.CreateDefaultConditionObject();
                rule.Set("requirements", conditionNode);
                requirements = new RuleConditionEditorViewModel(conditionNode, referenceResolver, onChanged);
                hasRequirements = true;
                OnPropertyChanged(nameof(Requirements));
                OnPropertyChanged();
                onChanged();
            }
            else
            {
                rule.Remove("requirements");
                requirements = null;
                hasRequirements = false;
                OnPropertyChanged(nameof(Requirements));
                OnPropertyChanged();
                onChanged();
            }
        }
    }

    public RuleConditionEditorViewModel? Requirements
    {
        get => requirements;
        private set => SetProperty(ref requirements, value);
    }

    public ObservableCollection<EventRuleEffectEditorViewModel> Effects { get; } = [];

    public IRelayCommand AddEffectCommand { get; }

    public IRelayCommand MoveRuleUpCommand { get; }

    public IRelayCommand MoveRuleDownCommand { get; }

    public void RefreshOrderState()
    {
        MoveRuleUpCommand.NotifyCanExecuteChanged();
        MoveRuleDownCommand.NotifyCanExecuteChanged();
    }

    private bool SetBoolean(string name, ref bool field, bool value)
    {
        if (field == value)
            return false;
        field = value;
        if (value)
            rule.Set(name, ContentJsonScalar.FromBoolean(true));
        else if (rule.Get(name) is not null)
            rule.Set(name, ContentJsonScalar.FromBoolean(false));
        return true;
    }

    private void RefreshTriggers()
    {
        Triggers.Clear();
        var trigger = rule.Get("trigger") as ContentJsonObject;
        var events = trigger?.Get("events") as ContentJsonArray;
        if (events is null)
            return;
        foreach (var item in events.Items)
        {
            if (item.Value is ContentJsonObject eventObject)
            {
                Triggers.Add(new EventRuleTriggerEditorViewModel(
                    eventObject,
                    onChanged,
                    RemoveTrigger,
                    () => Triggers.Count > 1));
            }
        }
        NotifyTriggerRemoveStates();
    }

    private void RefreshRequirements()
    {
        if (rule.Get("requirements") is ContentJsonObject conditionObject)
        {
            hasRequirements = true;
            requirements = new RuleConditionEditorViewModel(conditionObject, referenceResolver, onChanged);
        }
        else
        {
            hasRequirements = false;
            requirements = null;
        }
        OnPropertyChanged(nameof(HasRequirements));
        OnPropertyChanged(nameof(Requirements));
    }

    private void RefreshEffects()
    {
        Effects.Clear();
        if (rule.Get("effects") is not ContentJsonArray effects)
            return;
        foreach (var item in effects.Items)
        {
            if (item.Value is ContentJsonObject effectObject)
                AddEffectViewModel(effectObject);
        }
        NotifyEffectMoveStates();
    }

    private EventRuleEffectEditorViewModel AddEffectViewModel(ContentJsonObject effectObject)
    {
        EventRuleEffectEditorViewModel? viewModel = null;
        viewModel = new EventRuleEffectEditorViewModel(
            effectObject,
            referenceResolver,
            onChanged,
            MoveEffectUp,
            MoveEffectDown,
            RemoveEffect,
            () => viewModel is not null && Effects.IndexOf(viewModel) > 0,
            () => viewModel is not null && Effects.IndexOf(viewModel) < Effects.Count - 1);
        Effects.Add(viewModel);
        return viewModel;
    }

    private void AddTrigger()
    {
        var trigger = EventRuleJson.EnsureObject(rule, "trigger");
        var events = EventRuleJson.EnsureArray(trigger, "events");
        var eventId = EventCatalogue.Events[0].Id;
        var eventObject = new ContentJsonObject();
        eventObject.Add("event", ContentJsonScalar.FromString(eventId));
        events.Add(eventObject);
        Triggers.Add(new EventRuleTriggerEditorViewModel(
            eventObject,
            onChanged,
            RemoveTrigger,
            () => Triggers.Count > 1));
        NotifyTriggerRemoveStates();
        onChanged();
    }

    private void RemoveTrigger(EventRuleTriggerEditorViewModel trigger)
    {
        if (Triggers.Count <= 1)
            return;
        var events = (rule.Get("trigger") as ContentJsonObject)?.Get("events") as ContentJsonArray;
        if (events is null)
            return;
        var index = IndexOfNode(events, trigger.Node);
        if (index < 0)
            return;
        events.RemoveAt(index);
        Triggers.Remove(trigger);
        NotifyTriggerRemoveStates();
        onChanged();
    }

    private void NotifyTriggerRemoveStates()
    {
        foreach (var trigger in Triggers)
            trigger.NotifyRemoveState();
    }

    private void AddEffect()
    {
        var effects = EventRuleJson.EnsureArray(rule, "effects");
        var definition = EffectCatalogue.Effects[0];
        var effectObject = new ContentJsonObject();
        effectObject.Add("type", ContentJsonScalar.FromString(definition.Id));
        foreach (var field in definition.Properties)
        {
            effectObject.Add(
                field.Name,
                ContentJsonScalar.FromString(
                    field.ReferenceKind == ContentReferenceKind.None
                        ? string.Empty
                        : referenceResolver(field.ReferenceKind).FirstOrDefault()?.Id ?? string.Empty));
        }
        effects.Add(effectObject);
        AddEffectViewModel(effectObject);
        NotifyEffectMoveStates();
        onChanged();
    }

    private void RemoveEffect(EventRuleEffectEditorViewModel effect)
    {
        var effects = rule.Get("effects") as ContentJsonArray;
        if (effects is null)
            return;
        var index = IndexOfNode(effects, effect.Node);
        if (index < 0)
            return;
        effects.RemoveAt(index);
        Effects.Remove(effect);
        NotifyEffectMoveStates();
        onChanged();
    }

    private void MoveEffectUp(EventRuleEffectEditorViewModel effect) => MoveEffect(effect, -1);

    private void MoveEffectDown(EventRuleEffectEditorViewModel effect) => MoveEffect(effect, 1);

    private void MoveEffect(EventRuleEffectEditorViewModel effect, int delta)
    {
        var index = Effects.IndexOf(effect);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Effects.Count)
            return;
        var effects = rule.Get("effects") as ContentJsonArray;
        if (effects is null)
            return;
        var nodeIndex = IndexOfNode(effects, effect.Node);
        if (nodeIndex < 0)
            return;
        var targetNode = Effects[target];
        var targetNodeIndex = IndexOfNode(effects, targetNode.Node);
        if (targetNodeIndex < 0)
            return;
        var item = effects.Items[nodeIndex];
        effects.RemoveAt(nodeIndex);
        effects.Insert(targetNodeIndex, item);
        Effects.Move(index, target);
        NotifyEffectMoveStates();
        onChanged();
    }

    private void NotifyEffectMoveStates()
    {
        foreach (var effect in Effects)
            effect.NotifyMoveStateChanged();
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
