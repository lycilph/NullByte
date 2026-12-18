using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;
using NullByte.ContentEditor.ViewModels.Drawer;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    private static ShellViewModel CreateViewModel() => new(
        new WorkspaceViewModel(), new GraphViewModel(), new WizardsViewModel(), new OverviewViewModel(),
        new PublishViewModel(), new DrawerViewModel(new WorkspaceViewModel()), new NavigationService());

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

    [Fact]
    public void NavigateCommand_ValidSurface_UpdatesActiveSurface()
    {
        var navigation = new NavigationService();
        var viewModel = new ShellViewModel(new WorkspaceViewModel(), new GraphViewModel(), new WizardsViewModel(),
            new OverviewViewModel(), new PublishViewModel(), new DrawerViewModel(new WorkspaceViewModel()), navigation);
        viewModel.NavigateCommand.Execute("Graph");
        Assert.Equal("Graph", viewModel.CurrentSurface);
        Assert.Equal("Graph", navigation.CurrentSurface);
        Assert.IsType<GraphViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public void NavigateCommand_UnknownSurface_RejectsNavigation()
    {
        var viewModel = CreateViewModel();
        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.NavigateCommand.Execute("Unknown"));
        Assert.Equal("Workspace", viewModel.CurrentSurface);
        Assert.IsType<WorkspaceViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public void SelectCategoryCommand_ValidCategory_UpdatesWorkspaceSelection()
    {
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(), new OverviewViewModel(),
            new PublishViewModel(), new DrawerViewModel(workspace), new NavigationService());
        workspace.SelectCategoryCommand.Execute("Connections");
        Assert.Equal("Connections", workspace.SelectedCategory);
    }
}
