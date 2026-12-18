using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Workspace;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    private static ShellViewModel CreateViewModel() =>
        new(new WorkspaceViewModel(), new NavigationService());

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
    public void NavigateCommand_ValidSurface_UpdatesNavigationServiceAndCurrentSurface()
    {
        var navigation = new NavigationService();
        var viewModel = new ShellViewModel(new WorkspaceViewModel(), navigation);

        viewModel.NavigateCommand.Execute("Graph");

        Assert.Equal("Graph", viewModel.CurrentSurface);
        Assert.Equal("Graph", navigation.CurrentSurface);
    }

    [Fact]
    public void NavigateCommand_UnknownSurface_RejectsNavigation()
    {
        var viewModel = CreateViewModel();

        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.NavigateCommand.Execute("Unknown"));
        Assert.Equal("Workspace", viewModel.CurrentSurface);
    }

    [Fact]
    public void SelectCategoryCommand_ValidCategory_UpdatesWorkspaceSelection()
    {
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new NavigationService());

        workspace.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", workspace.SelectedCategory);
    }
}
