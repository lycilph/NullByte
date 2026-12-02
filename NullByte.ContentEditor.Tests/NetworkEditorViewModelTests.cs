using NullByte.Content;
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

        n00dles.IsSelected = true;

        Assert.Same(n00dles, viewModel.SelectedServer);

        n00dles.MaximumRam = 16;
        var savedServer = Assert.Single(viewModel.ToDefinition().Servers, server => server.Hostname == "n00dles");
        Assert.Equal(16, savedServer.MaximumRam);

        n00dles.IsSelected = false;

        Assert.Null(viewModel.SelectedServer);
    }

    [Fact]
    public void AddServerCommand_AddsValidServerAndSelectsIt()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();

        viewModel.AddServerCommand.Execute(null);

        var server = Assert.Single(viewModel.Nodes, node => node.Hostname == "server-1");
        Assert.Same(server, viewModel.SelectedServer);
        Assert.True(server.IsSelected);
        Assert.DoesNotContain(viewModel.Connections, connection =>
            ReferenceEquals(connection.Source, server.Outputs[0]) ||
            ReferenceEquals(connection.Target, server.Inputs[0]));

        viewModel.Validate();
    }

    [Fact]
    public void AddServerCommand_CreatesUniqueHostnames()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();

        viewModel.AddServerCommand.Execute(null);
        viewModel.AddServerCommand.Execute(null);

        Assert.Contains(viewModel.Nodes, node => node.Hostname == "server-1");
        Assert.Contains(viewModel.Nodes, node => node.Hostname == "server-2");
    }

    [Fact]
    public void RemoveServerCommand_RemovesSelectedServerAndAttachedConnections()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var n00dles = Assert.Single(viewModel.Nodes, node => node.Hostname == "n00dles");
        n00dles.IsSelected = true;

        var originalConnectionCount = viewModel.Connections.Count;
        var attachedConnectionCount = viewModel.Connections.Count(connection =>
            n00dles.Inputs.Contains(connection.Target) || n00dles.Outputs.Contains(connection.Source));
        viewModel.RemoveServerCommand.Execute(null);

        Assert.DoesNotContain(n00dles, viewModel.Nodes);
        Assert.Null(viewModel.SelectedServer);
        Assert.Equal(originalConnectionCount - attachedConnectionCount, viewModel.Connections.Count);
        Assert.Equal(2, attachedConnectionCount);
        Assert.DoesNotContain(viewModel.Connections, connection =>
            ReferenceEquals(connection.Source, n00dles.Outputs[0]) ||
            ReferenceEquals(connection.Target, n00dles.Inputs[0]));
    }

    [Fact]
    public void RemoveServerCommand_CannotRemoveHome()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();
        var home = Assert.Single(viewModel.Nodes, node => node.Hostname == "home");
        home.IsSelected = true;

        Assert.False(viewModel.RemoveServerCommand.CanExecute(null));

        viewModel.RemoveServerCommand.Execute(null);

        Assert.Contains(home, viewModel.Nodes);
        Assert.Equal(15, viewModel.Connections.Count);
    }

    [Fact]
    public void ToDefinition_IncludesAddedServerAndExcludesRemovedServer()
    {
        var viewModel = NetworkEditorViewModel.LoadDefault();

        viewModel.AddServerCommand.Execute(null);
        var added = Assert.Single(viewModel.Nodes, node => node.Hostname == "server-1");
        added.IsSelected = true;
        viewModel.RemoveServerCommand.Execute(null);

        var definition = viewModel.ToDefinition();

        Assert.DoesNotContain(definition.Servers, server => server.Hostname == "server-1");
        Assert.Contains(definition.Servers, server => server.Hostname == "home");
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

        var sigma = Assert.Single(viewModel.Nodes, node => node.Hostname == "sigma-cosmetics");
        n00dles.MaximumRam = 16;
        n00dles.RequiredHackingLevel = 12;
        n00dles.HasRootAccess = true;
        sigma.Ports = "ssh, ftp";
        sigma.RequiredPorts = 2;

        var definition = viewModel.ToDefinition();
        var savedServer = Assert.Single(definition.Servers, server => server.Hostname == "n00dles");
        var savedSigma = Assert.Single(definition.Servers, server => server.Hostname == "sigma-cosmetics");

        Assert.Equal(16, savedServer.MaximumRam);
        Assert.Equal(12, savedServer.RequiredHackingLevel);
        Assert.True(savedServer.HasRootAccess);
        Assert.Equal(new[] { "ssh", "ftp" }, savedSigma.Ports);
        Assert.Equal(2, savedSigma.RequiredPorts);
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
