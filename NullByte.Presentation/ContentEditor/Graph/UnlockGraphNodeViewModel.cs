using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.ContentEditor.Graph;

public sealed class UnlockGraphNodeViewModel : ObservableObject
{
    private bool isSelected;
    private bool isDimmed;

    public UnlockGraphNodeViewModel(UnlockGraphNode definition, UnlockGraphPoint position)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        Position = position;
        BadgeText = BuildBadgeText(definition);
    }

    public UnlockGraphNode Definition { get; }

    public string Id => Definition.Id;

    public UnlockGraphNodeKind Kind => Definition.Kind;

    public string Label => Definition.Label;

    public string Detail => Definition.Detail;

    public UnlockGraphTarget? Target => Definition.Target;

    public IReadOnlyList<NullByte.Presentation.ContentEditor.ContentDiagnostic> Diagnostics => Definition.Diagnostics;

    public bool HasDiagnostics => Diagnostics.Count > 0;

    public bool IsCycle => Definition.IsCycle;

    public bool IsOrphan => Definition.IsOrphan;

    public bool IsUnreferencedSource => Definition.IsUnreferencedSource;

    public bool IsMissingReference => Kind == UnlockGraphNodeKind.MissingReference;

    public bool HasBadges => BadgeText.Length > 0;

    public string BadgeText { get; }

    public string KindLabel => Kind switch
    {
        UnlockGraphNodeKind.Initial => "SOURCE",
        UnlockGraphNodeKind.Unlock => "UNLOCK",
        UnlockGraphNodeKind.Rule => "RULE",
        UnlockGraphNodeKind.Milestone => "MILESTONE",
        UnlockGraphNodeKind.Program => "PROGRAM",
        UnlockGraphNodeKind.Hardware => "HARDWARE",
        UnlockGraphNodeKind.JournalGuide => "GUIDE",
        UnlockGraphNodeKind.Condition => "CONDITION",
        UnlockGraphNodeKind.MissingReference => "MISSING",
        _ => "NODE"
    };

    public UnlockGraphPoint Position { get; }

    public double X => Position.X;

    public double Y => Position.Y;

    public double NodeWidth => UnlockGraphLayoutEngine.NodeWidth;

    public double NodeHeight => UnlockGraphLayoutEngine.NodeHeight;

    public UnlockGraphPoint LocationPoint => Position;

    public UnlockGraphConnectorViewModel InputConnector { get; } = new();

    public UnlockGraphConnectorViewModel OutputConnector { get; } = new();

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
        $"{KindLabel} {Label}" +
        (HasBadges ? ", " + BadgeText : string.Empty) +
        (HasDiagnostics ? ", has diagnostics" : string.Empty);

    private static string BuildBadgeText(UnlockGraphNode definition)
    {
        var badges = new List<string>();
        if (definition.Kind == UnlockGraphNodeKind.MissingReference)
            badges.Add("MISSING");
        if (definition.IsCycle)
            badges.Add("CYCLE");
        if (definition.IsOrphan)
            badges.Add("ORPHAN");
        if (definition.IsUnreferencedSource)
            badges.Add("UNREFERENCED");
        if (definition.Diagnostics.Count > 0 && definition.Kind != UnlockGraphNodeKind.MissingReference)
            badges.Add("DIAGNOSTIC");
        return string.Join(" · ", badges);
    }
}
