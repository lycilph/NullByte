namespace NullByte.ContentEditor.ViewModels.Workspace;

public partial class WorkspaceViewModel
{
    public NetworkDetailViewModel Detail { get; private set; } = null!;
    public ProgressionDetailViewModel ProgressionDetail { get; private set; } = null!;
    public ProgressionCatalogDetailViewModel ProgressionCatalogDetail { get; private set; } = null!;

    private void InitializeDetail()
    {
        Detail = new NetworkDetailViewModel(contentSession, RefreshRows, NavigateToCatalogItem);
        ProgressionDetail = new ProgressionDetailViewModel(contentSession, RefreshRows, NavigateToCatalogItem);
        ProgressionCatalogDetail = new ProgressionCatalogDetailViewModel(contentSession, RefreshRows, NavigateToCatalogItem);
    }

    private void NavigateToCatalogItem(string category, string itemId)
    {
        SelectCategoryCommand.Execute(category);
        var row = FilteredRows.FirstOrDefault(item =>
            item.Id.Equals(itemId, StringComparison.OrdinalIgnoreCase));
        if (row is not null)
            SelectedRow = row;
    }

    public void RefreshFromWorkingCopy() => RefreshRows();
}
