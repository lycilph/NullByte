using NullByte.Domain.Networking;
using NullByte.Domain.Tests.Infrastructure;

namespace NullByte.Domain.Tests;

public sealed class NetworkTests
{
    [Fact]
    public void AddServer_DuplicateHostnameIgnoringCase_ThrowsInvalidOperationException()
    {
        var network = new Network();
        network.AddServer(DomainFactory.CreateServer("home"));

        Assert.Throws<InvalidOperationException>(() => network.AddServer(DomainFactory.CreateServer("HOME")));
    }

    [Fact]
    public void RenameServer_ValidNewHostname_UpdatesHostnameLookup()
    {
        var network = new Network();
        var server = DomainFactory.CreateServer("home");
        network.AddServer(server);

        network.RenameServer(server.Id, "gateway");

        Assert.Null(network.FindByHostname("home"));
        Assert.Same(server, network.FindByHostname("GATEWAY"));
    }

    [Fact]
    public void RenameServer_HostnameAlreadyInUse_LeavesExistingNameUnchanged()
    {
        var network = new Network();
        var first = DomainFactory.CreateServer("home");
        var second = DomainFactory.CreateServer("n00dles");
        network.AddServer(first);
        network.AddServer(second);

        Assert.Throws<InvalidOperationException>(() => network.RenameServer(second.Id, "HOME"));

        Assert.Equal("n00dles", second.Hostname);
        Assert.Same(first, network.FindByHostname("home"));
    }

    [Fact]
    public void Connect_ValidServers_CreatesUndirectedConnection()
    {
        var network = new Network();
        var first = DomainFactory.CreateServer("home");
        var second = DomainFactory.CreateServer("n00dles");
        network.AddServer(first);
        network.AddServer(second);

        network.Connect(first.Id, second.Id);

        Assert.Contains(second, network.GetConnectedServers(first.Id));
        Assert.Contains(first, network.GetConnectedServers(second.Id));
    }

    [Fact]
    public void Connect_AlreadyConnectedServers_ThrowsInvalidOperationException()
    {
        var network = new Network();
        var first = DomainFactory.CreateServer("home");
        var second = DomainFactory.CreateServer("n00dles");
        network.AddServer(first);
        network.AddServer(second);
        network.Connect(first.Id, second.Id);

        Assert.Throws<InvalidOperationException>(() => network.Connect(second.Id, first.Id));
    }

    [Fact]
    public void Connect_SameServer_ThrowsArgumentException()
    {
        var network = new Network();
        var server = DomainFactory.CreateServer();
        network.AddServer(server);

        Assert.Throws<ArgumentException>(() => network.Connect(server.Id, server.Id));
    }

    [Fact]
    public void Disconnect_ExistingConnection_RemovesBothDirections()
    {
        var network = new Network();
        var first = DomainFactory.CreateServer("home");
        var second = DomainFactory.CreateServer("n00dles");
        network.AddServer(first);
        network.AddServer(second);
        network.Connect(first.Id, second.Id);

        var removed = network.Disconnect(first.Id, second.Id);

        Assert.True(removed);
        Assert.Empty(network.GetConnectedServers(first.Id));
        Assert.Empty(network.GetConnectedServers(second.Id));
    }
}
