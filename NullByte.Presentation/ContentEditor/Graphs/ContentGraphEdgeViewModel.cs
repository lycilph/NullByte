using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed class ContentGraphEdgeViewModel : ObservableObject
{
    private bool isSelected;
    private bool isDimmed;

    public ContentGraphEdgeViewModel(
        ContentGraphEdge definition,
        ContentGraphNodeViewModel source,
        ContentGraphNodeViewModel target,
        IReadOnlyList<ContentDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        Definition = definition;
        SourceNode = source;
        TargetNode = target;
        Diagnostics = diagnostics;
    }

    public ContentGraphEdge Definition { get; }

    public string Id => Definition.Id;

    public ContentGraphNodeViewModel SourceNode { get; }

    public ContentGraphNodeViewModel TargetNode { get; }

    public ContentGraphConnectorViewModel Source => SourceNode.OutputConnector;

    public ContentGraphConnectorViewModel Target => TargetNode.InputConnector;

    public string Label => Definition.Label;

    public string KindLabel => Definition.KindLabel;

    public string? JsonPath => Definition.JsonPath;

    public bool IsInvalid => Definition.IsInvalid;

    public IReadOnlyList<ContentDiagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count > 0;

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

    public string AutomationName =>
        $"{Label} relationship from {SourceNode.Label} to {TargetNode.Label}" +
        (IsInvalid ? ", invalid reference" : string.Empty) +
        (HasDiagnostics ? ", has diagnostics" : string.Empty);
}
