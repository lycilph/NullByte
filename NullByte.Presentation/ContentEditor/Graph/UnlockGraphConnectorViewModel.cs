using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graph;

/// <summary>Anchor point for one end of a graph edge; the view reports element centres back here.</summary>
public sealed class UnlockGraphConnectorViewModel : ObservableObject
{
    private UnlockGraphPoint anchor;

    public UnlockGraphPoint Anchor
    {
        get => anchor;
        set => SetProperty(ref anchor, value);
    }

    public bool IsConnected => true;
}
