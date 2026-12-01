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
    public void Nodes_ExposeConnectorCollectionsAndKeepAnchorsTracked()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();

        Assert.All(viewModel.Nodes, node =>
        {
            var input = Assert.Single(node.Inputs);
            var output = Assert.Single(node.Outputs);

            Assert.True(input.IsConnected);
            Assert.True(output.IsConnected);
        });
    }

    [Fact]
    public void SelectingNode_UpdatesSelectedServerForPropertiesPanel()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");

        viewModel.SelectedServers.Add(n00dles);

        Assert.Same(n00dles, viewModel.SelectedServer);

        n00dles.MaximumRam = 16;
        var savedServer = Assert.Single(viewModel.ToDefinition().Servers, server => server.Hostname == "n00dles");
        Assert.Equal(16, savedServer.MaximumRam);

        viewModel.SelectedServers.Remove(n00dles);

        Assert.Null(viewModel.SelectedServer);
    }

    [Fact]
    public void PendingConnectionCommands_AddConnectionBetweenOutputAndInput()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var home = Assert.Single(viewModel.Nodes, node => node.Hostname == "home");
        var nullServer = Assert.Single(viewModel.Nodes, node => node.Hostname == "null");
        var output = Assert.Single(home.Outputs);
        var input = Assert.Single(nullServer.Inputs);

        viewModel.PendingConnection.StartedCommand.Execute(output);
        viewModel.PendingConnection.CompletedCommand.Execute(input);

        Assert.Equal(16, viewModel.Connections.Count);
        Assert.Contains(viewModel.Connections, connection =>
            ReferenceEquals(connection.Source, output) &&
            ReferenceEquals(connection.Target, input));
    }

    [Fact]
    public void DeleteSelectedConnectionsCommand_RemovesOnlySelectedConnections()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var selectedConnection = viewModel.Connections[0];
        var unselectedConnection = viewModel.Connections[1];
        selectedConnection.IsSelected = true;

        viewModel.DeleteSelectedConnectionsCommand.Execute(null);

        Assert.Equal(14, viewModel.Connections.Count);
        Assert.DoesNotContain(selectedConnection, viewModel.Connections);
        Assert.Contains(unselectedConnection, viewModel.Connections);
    }

    [Fact]
    public void RemoveConnectionCommand_RemovesSpecifiedConnection()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var connection = viewModel.Connections[0];

        viewModel.RemoveConnectionCommand.Execute(connection);

        Assert.Equal(14, viewModel.Connections.Count);
        Assert.DoesNotContain(connection, viewModel.Connections);
    }

    [Fact]
    public void DisconnectConnectorCommand_RemovesConnectionsAttachedToConnector()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");
        var input = Assert.Single(n00dles.Inputs);

        viewModel.DisconnectConnectorCommand.Execute(input);

        Assert.Equal(14, viewModel.Connections.Count);
        Assert.DoesNotContain(viewModel.Connections, connection =>
            ReferenceEquals(connection.Source, input) || ReferenceEquals(connection.Target, input));
        Assert.True(input.IsConnected);
    }

    [Fact]
    public void ServerProperties_AreEditableAndIncludedInSavedDefinition()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");

        n00dles.MaximumRam = 16;
        n00dles.RequiredHackingLevel = 12;
        n00dles.HasRootAccess = true;

        var definition = viewModel.ToDefinition();
        var savedServer = Assert.Single(definition.Servers, server => server.Hostname == "n00dles");

        Assert.Equal(16, savedServer.MaximumRam);
        Assert.Equal(12, savedServer.RequiredHackingLevel);
        Assert.True(savedServer.HasRootAccess);
    }

    [Fact]
    public void Validate_UsesRuntimeValidationForServerCharacteristics()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");
        n00dles.MaximumMoney = 1;

        Assert.Throws<ArgumentOutOfRangeException>(viewModel.Validate);
    }

    [Fact]
    public void ToDefinition_PreservesConnectionsAfterServerRename()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");
        n00dles.Hostname = "noodles";

        var definition = viewModel.ToDefinition();

        Assert.Contains(definition.Servers, server => server.Hostname == "noodles");
        Assert.Contains(definition.Connections, connection =>
            connection.From == "home" && connection.To == "noodles");
    }
}