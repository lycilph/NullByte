using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graph;

public sealed class UnlockGraphNodeFilterViewModel : ObservableObject
{
    private readonly Action changed;
    private bool isVisible = true;
    private int count;

    public UnlockGraphNodeFilterViewModel(
        UnlockGraphNodeKind kind,
        string label,
        Action changed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(changed);
        Kind = kind;
        Label = label;
        this.changed = changed;
    }

    public UnlockGraphNodeKind Kind { get; }

    public string Label { get; }

    public int Count
    {
        get => count;
        internal set
        {
            if (SetProperty(ref count, value))
                OnPropertyChanged(nameof(DisplayLabel));
        }
    }

    public bool IsVisible
    {
        get => isVisible;
        set
        {
            if (SetProperty(ref isVisible, value))
                changed();
        }
    }

    public string DisplayLabel => $"{Label} ({Count})";
}
