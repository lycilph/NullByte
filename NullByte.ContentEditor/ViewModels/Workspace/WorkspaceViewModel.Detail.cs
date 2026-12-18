namespace NullByte.ContentEditor.ViewModels.Workspace;

public partial class WorkspaceViewModel
{
    public NetworkDetailViewModel Detail { get; private set; } = null!;

    private void InitializeDetail()
    {
        Detail = new NetworkDetailViewModel(contentSession, RefreshRows);
    }

    public void RefreshFromWorkingCopy() => RefreshRows();
}
