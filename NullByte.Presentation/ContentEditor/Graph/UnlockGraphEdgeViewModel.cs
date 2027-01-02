using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graph;

public sealed class UnlockGraphEdgeViewModel : ObservableObject
{
    private bool isSelected;
    private bool isDimmed;
    private bool isVisible = true;

    public UnlockGraphEdgeViewModel(
        UnlockGraphEdge definition,
        UnlockGraphNodeViewModel source,
        UnlockGraphNodeViewModel target)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        Definition = definition;
        SourceNode = source;
        TargetNode = target;
    }

    public UnlockGraphEdge Definition { get; }

    public string Id => Definition.Id;

    public UnlockGraphNodeViewModel SourceNode { get; }

    public UnlockGraphNodeViewModel TargetNode { get; }

    public UnlockGraphConnectorViewModel Source => SourceNode.OutputConnector;

    public UnlockGraphConnectorViewModel Target => TargetNode.InputConnector;

    public UnlockGraphEdgeKind Kind => Definition.Kind;

    public string Label => Definition.Label;

    public bool IsCycle => Definition.IsCycle;

    public bool IsInvalid => Definition.IsInvalid;

    public bool HasDiagnostics => Definition.Diagnostics.Count > 0;

    public UnlockGraphTarget? TargetNavigation => Definition.Target;

    public bool IsSelected
    {
        get => isSelected;
        set => SetProperty(ref isSelected, value);
    }

    public bool IsDimmed
    {
        get => isDimmed;
        set => SetProperty(ref isDimmed, value);
    }

    public bool IsVisible
    {
        get => isVisible;
        set => SetProperty(ref isVisible, value);
    }

    public string AutomationName =>
        $"{Label} relationship from {SourceNode.Label} to {TargetNode.Label}" +
        (IsCycle ? ", cycle" : string.Empty) +
        (IsInvalid ? ", invalid reference" : string.Empty);
}
