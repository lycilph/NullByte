using NullByte.ContentEditor.ViewModels.Shell;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    [Fact]
    public void ToggleDrawerCommand_ExpandedDrawer_CollapsesDrawer()
    {
        var viewModel = new ShellViewModel(new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel());

        viewModel.ToggleDrawerCommand.Execute(null);

        Assert.False(viewModel.IsDrawerExpanded);
        Assert.Equal(36, viewModel.DrawerHeight);
        Assert.False(viewModel.IsDrawerContentVisible);
    }

    [Fact]
    public void SelectDrawerTabCommand_ValidTab_UpdatesVisiblePanel()
    {
        var viewModel = new ShellViewModel(new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel());

        viewModel.SelectDrawerTabCommand.Execute("JSON");

        Assert.Equal("JSON", viewModel.SelectedDrawerTab);
        Assert.False(viewModel.IsProblemsPanelVisible);
        Assert.True(viewModel.IsJsonPanelVisible);
        Assert.False(viewModel.IsOutputPanelVisible);
    }

    [Fact]
    public void NavigateCommand_ValidSurface_UpdatesCurrentSurfaceAndRaisesRequest()
    {
        var viewModel = new ShellViewModel(new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel());
        string? requestedSurface = null;
        viewModel.SurfaceRequested += (_, surface) => requestedSurface = surface;

        viewModel.NavigateCommand.Execute("Graph");

        Assert.Equal("Graph", viewModel.CurrentSurface);
        Assert.Equal("Graph", requestedSurface);
    }

    [Fact]
    public void SelectCategoryCommand_ValidCategory_UpdatesSelectionAndRaisesRequest()
    {
        var viewModel = new ShellViewModel(new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel());
        string? requestedCategory = null;
        viewModel.CategoryRequested += (_, category) => requestedCategory = category;

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", viewModel.SelectedCategory);
        Assert.Equal("Connections", requestedCategory);
    }
}
