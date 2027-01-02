using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed class ContentGraphNodeViewModel : ObservableObject
{
    private readonly Action<string, ContentGraphPoint>? moved;
    private ContentGraphNode definition;
    private IReadOnlyList<ContentDiagnostic> diagnostics;
    private ContentGraphPoint location;
    private bool isSelected;
    private bool isDimmed;

    public ContentGraphNodeViewModel(
        ContentGraphNode definition,
        ContentGraphPoint location,
        Action<string, ContentGraphPoint>? moved,
        IReadOnlyList<ContentDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(definition);
        this.definition = definition;
        this.location = location;
        this.moved = moved;
        this.diagnostics = diagnostics;
        InputConnector = new ContentGraphConnectorViewModel(definition.Id, isOutput: false);
        OutputConnector = new ContentGraphConnectorViewModel(definition.Id, isOutput: true);
    }

    public ContentGraphNode Definition => definition;

    public string Id => definition.Id;

    public string Label => definition.Label;

    public string Detail => definition.Detail;

    public string KindLabel => definition.KindLabel;

    public string? ContentTypeId => definition.ContentTypeId;

    public string? DefinitionId => definition.DefinitionId;

    public string? JsonPath => definition.JsonPath;

    public bool IsMissingReference => definition.IsMissingReference;

    public string BadgeText => BuildBadgeText();

    public bool HasBadges => BadgeText.Length > 0;

    public IReadOnlyList<ContentDiagnostic> Diagnostics => diagnostics;

    public bool HasDiagnostics => diagnostics.Count > 0;

    public ObservableCollection<ContentGraphAttachmentViewModel> Attachments { get; } = [];

    public ContentGraphPoint LocationPoint
    {
        get => location;
        set
        {
            if (SetProperty(ref location, value))
                moved?.Invoke(Id, value);
        }
    }

    public double X => location.X;

    public double Y => location.Y;

    public double NodeWidth => ContentGraphLayoutEngine.NodeWidth;

    public double NodeHeight => ContentGraphLayoutEngine.NodeHeight;

    public ContentGraphConnectorViewModel InputConnector { get; }

    public ContentGraphConnectorViewModel OutputConnector { get; }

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

    internal void Update(
        ContentGraphNode updated,
        ContentGraphPoint updatedLocation,
        IReadOnlyList<ContentDiagnostic> updatedDiagnostics)
    {
        definition = updated;
        diagnostics = updatedDiagnostics;
        SetLocationWithoutNotify(updatedLocation);
        OnPropertyChanged(nameof(Definition));
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(KindLabel));
        OnPropertyChanged(nameof(ContentTypeId));
        OnPropertyChanged(nameof(DefinitionId));
        OnPropertyChanged(nameof(JsonPath));
        OnPropertyChanged(nameof(IsMissingReference));
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(HasBadges));
        OnPropertyChanged(nameof(Diagnostics));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(AutomationName));
    }

    internal void SetLocationWithoutNotify(ContentGraphPoint updated)
    {
        if (location == updated)
            return;
        location = updated;
        OnPropertyChanged(nameof(LocationPoint));
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }

    private string BuildBadgeText()
    {
        var badges = new List<string>();
        if (!string.IsNullOrWhiteSpace(definition.Badge))
            badges.Add(definition.Badge);
        if (definition.IsMissingReference && !badges.Contains("MISSING", StringComparer.Ordinal))
            badges.Add("MISSING");
        if (HasDiagnostics && !definition.IsMissingReference)
            badges.Add("DIAGNOSTIC");
        return string.Join(" · ", badges.Distinct(StringComparer.Ordinal));
    }
}

public sealed class ContentGraphAttachmentViewModel : ObservableObject
{
    private bool isSelected;

    public ContentGraphAttachmentViewModel(string id, string label, string kind, string ownerNodeId = "")
    {
        Id = id;
        Label = label;
        Kind = kind;
        OwnerNodeId = ownerNodeId;
    }

    public string Id { get; }

    public string Label { get; }

    public string Kind { get; }

    public string OwnerNodeId { get; }

    public bool IsSelected
    {
        get => isSelected;
        set => SetProperty(ref isSelected, value);
    }

    public string AutomationName => $"{Kind} {Label}";
}
