using NullByte.ContentEditor.ViewModels.Workspace;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class WorkspaceViewModelTests
{
    [Fact]
    public void Constructor_LoadsRepresentativeServersAndSelectsFirstRow()
    {
        var viewModel = new WorkspaceViewModel();

        Assert.Equal("Servers", viewModel.SelectedCategory);
        Assert.NotEmpty(viewModel.FilteredRows);
        Assert.Same(viewModel.FilteredRows[0], viewModel.SelectedRow);
        Assert.Equal($"{viewModel.FilteredRows.Count} items", viewModel.ResultCountText);
    }

    [Fact]
    public void SearchTextChanged_FiltersCurrentCatalogAndUpdatesSelection()
    {
        var viewModel = new WorkspaceViewModel();

        viewModel.SearchText = "harbor";

        Assert.Single(viewModel.FilteredRows);
        Assert.Equal("harbor", viewModel.SelectedRow?.Id);
        Assert.Equal("1 items", viewModel.ResultCountText);
    }

    [Fact]
    public void SelectCategoryCommand_ChangesCatalogAndClearsSearch()
    {
        var viewModel = new WorkspaceViewModel
        {
            SearchText = "harbor"
        };

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", viewModel.SelectedCategory);
        Assert.Equal(string.Empty, viewModel.SearchText);
        Assert.NotEmpty(viewModel.FilteredRows);
        Assert.Contains("network.json", viewModel.CatalogSubtitle);
    }
}
