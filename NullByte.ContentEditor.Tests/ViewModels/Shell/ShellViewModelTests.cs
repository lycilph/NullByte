using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.Services.Navigation;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    private static ShellViewModel CreateViewModel() => new(
        new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel(), new NavigationService());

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
    public void SelectCategoryCommand_ValidCategory_UpdatesWorkspaceSelection()
    {
        var workspace = new NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace);

        workspace.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", workspace.SelectedCategory);
    }
}
