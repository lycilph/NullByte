using NullByte.ContentEditor.ViewModels.Shell;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    [Fact]
    public void NavigateCommand_ValidSurface_UpdatesCurrentSurfaceAndRaisesRequest()
    {
        var viewModel = new ShellViewModel();
        string? requestedSurface = null;
        viewModel.SurfaceRequested += (_, surface) => requestedSurface = surface;

        viewModel.NavigateCommand.Execute("Graph");

        Assert.Equal("Graph", viewModel.CurrentSurface);
        Assert.Equal("Graph", requestedSurface);
    }

    [Fact]
    public void SelectCategoryCommand_ValidCategory_UpdatesSelectionAndRaisesRequest()
    {
        var viewModel = new ShellViewModel();
        string? requestedCategory = null;
        viewModel.CategoryRequested += (_, category) => requestedCategory = category;

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", viewModel.SelectedCategory);
        Assert.Equal("Connections", requestedCategory);
    }
}
