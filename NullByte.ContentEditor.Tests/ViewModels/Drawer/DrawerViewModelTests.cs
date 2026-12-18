using NullByte.ContentEditor.ViewModels.Drawer;
using NullByte.ContentEditor.ViewModels.Workspace;

namespace NullByte.ContentEditor.Tests.ViewModels.Drawer;

public sealed class DrawerViewModelTests
{
    private static DrawerViewModel CreateViewModel() => new(new WorkspaceViewModel());

    [Fact]
    public void ToggleDrawerCommand_ExpandedDrawer_CollapsesDrawer()
    {
        var viewModel = CreateViewModel();
        viewModel.ToggleDrawerCommand.Execute(null);
        Assert.False(viewModel.IsDrawerExpanded);
        Assert.Equal(36, viewModel.DrawerHeight);
        Assert.False(viewModel.IsDrawerContentVisible);
    }

    [Fact]
    public void SelectDrawerTabCommand_ValidTab_UpdatesVisiblePanel()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectDrawerTabCommand.Execute("JSON");
        Assert.Equal("JSON", viewModel.SelectedDrawerTab);
        Assert.False(viewModel.IsProblemsPanelVisible);
        Assert.True(viewModel.IsJsonPanelVisible);
        Assert.False(viewModel.IsOutputPanelVisible);
    }
}
