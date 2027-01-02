using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graphs;

/// <summary>Anchor point for one end of an editable graph edge.</summary>
public sealed class ContentGraphConnectorViewModel : ObservableObject
{
    private ContentGraphPoint anchor;

    public ContentGraphConnectorViewModel(string nodeId, bool isOutput)
    {
        NodeId = nodeId;
        IsOutput = isOutput;
    }

    public string NodeId { get; }

    public bool IsOutput { get; }

    public ContentGraphPoint Anchor
    {
        get => anchor;
        set => SetProperty(ref anchor, value);
    }

    public bool IsConnected => true;
}
