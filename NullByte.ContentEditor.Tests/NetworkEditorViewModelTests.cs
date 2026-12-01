using NullByte.ContentEditor;

namespace NullByte.ContentEditor.Tests;

public sealed class NetworkEditorViewModelTests
{
    [Fact]
    public void LoadDefault_LoadsInitialNetworkIntoGraph()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();

        Assert.Equal(12, viewModel.Nodes.Count);
        Assert.Equal(15, viewModel.Connections.Count);
        Assert.Contains(viewModel.Nodes, node => node.Hostname == "home");
        Assert.Contains(viewModel.Nodes, node => node.Hostname == "null");
    }

    [Fact]
    public void PendingConnectionCommands_AddConnectionBetweenOutputAndInput()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var home = Assert.Single(viewModel.Nodes.Where(node => node.Hostname == "home"));
        var nullServer = Assert.Single(viewModel.Nodes.Where(node => node.Hostname == "null"));

        viewModel.PendingConnection.StartedCommand.Execute(home.Output);
        viewModel.PendingConnection.CompletedCommand.Execute(nullServer.Input);

        Assert.Equal(16, viewModel.Connections.Count);
        Assert.Contains(viewModel.Connections, connection =>
            ReferenceEquals(connection.Source, home.Output) &&
            ReferenceEquals(connection.Target, nullServer.Input));
        Assert.True(home.Output.IsConnected);
        Assert.True(nullServer.Input.IsConnected);
    }

    [Fact]
    public void DisconnectConnectorCommand_RemovesConnectionsAttachedToConnector()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes.Where(node => node.Hostname == "n00dles"));

        viewModel.DisconnectConnectorCommand.Execute(n00dles.Input);

        Assert.Equal(14, viewModel.Connections.Count);
        Assert.False(n00dles.Input.IsConnected);
    }
}
