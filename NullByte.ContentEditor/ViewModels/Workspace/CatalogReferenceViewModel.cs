using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>A navigable relationship from the selected catalog item to another item.</summary>
public sealed class CatalogReferenceViewModel
{
    public string Category { get; }
    public string ItemId { get; }
    public string Label { get; }
    public string Relationship { get; }
    public IRelayCommand NavigateCommand { get; }

    public CatalogReferenceViewModel(
        string category,
        string itemId,
        string label,
        string relationship,
        Action<string, string> navigate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(relationship);
        ArgumentNullException.ThrowIfNull(navigate);

        Category = category;
        ItemId = itemId;
        Label = label;
        Relationship = relationship;
        NavigateCommand = new RelayCommand(() => navigate(Category, ItemId));
    }
}
