using NullByte.ContentEditor.ViewModels.Graph;

namespace NullByte.ContentEditor.Tests.ViewModels.Graph;

public sealed class GraphViewModelTests
{
    [Fact]
    public void Constructor_BuildsRepresentativeGraphAndSelectsNarrativeNode()
    {
        var viewModel = new GraphViewModel();

        Assert.Equal(6, viewModel.Nodes.Count);
        Assert.Equal(6, viewModel.Connections.Count);
        Assert.Equal("system.tidelane-first-hack", viewModel.SelectedNode?.Id);
    }

    [Fact]
    public void SelectNodeCommand_NodeSelected_UpdatesSelectedNodeState()
    {
        var viewModel = new GraphViewModel();
        var node = viewModel.Nodes[0];

        viewModel.SelectNodeCommand.Execute(node);

        Assert.Same(node, viewModel.SelectedNode);
        Assert.True(node.IsSelected);
        Assert.All(viewModel.Nodes.Where(candidate => !ReferenceEquals(candidate, node)),
            candidate => Assert.False(candidate.IsSelected));
    }

    [Fact]
    public void LayerVisibilityChanged_ProgressionDisabled_HidesProgressionNodesAndConnections()
    {
        var viewModel = new GraphViewModel();

        viewModel.IsProgressionLayerVisible = false;

        Assert.All(viewModel.Nodes.Where(node => node.Layer == "Progression"),
            node => Assert.False(node.IsLayerVisible));
        Assert.All(viewModel.Connections.Where(connection => connection.Layer == "Progression"),
            connection => Assert.False(connection.IsLayerVisible));
        Assert.All(viewModel.Nodes.Where(node => node.Layer != "Progression"),
            node => Assert.True(node.IsLayerVisible));
    }
}
