using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>Presentation state for one collapsible section in a catalog detail panel.</summary>
public sealed partial class CatalogDetailSectionViewModel : ObservableObject
{
    public CatalogDetailSectionDefinition Definition { get; }

    public string Id => Definition.Id;
    public string Title => Definition.Title;

    [ObservableProperty]
    private bool isExpanded = true;

    public CatalogDetailSectionViewModel(CatalogDetailSectionDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
    }
}
