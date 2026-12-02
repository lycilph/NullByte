using NullByte.Core.Domain;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Domain;

public sealed class ServerPortTests
{
    [Fact]
    public void Server_WithoutPorts_ExposesNoneAndNeedsNone()
    {
        var server = TestServers.Create("alpha");

        Assert.Empty(server.Ports);
        Assert.Equal(0, server.RequiredPorts);
        Assert.Empty(server.OpenPorts);
        Assert.True(server.HasEnoughOpenPorts);
    }

    [Fact]
    public void Server_KeepsThePortsItWasGivenInOrder()
    {
        var server = TestServers.Create("alpha", ports: ["http", "ssh"], requiredPorts: 1);

        Assert.Equal(new[] { "http", "ssh" }, server.Ports);
        Assert.True(server.HasPort("SSH"));
        Assert.False(server.HasPort("ftp"));
    }

    [Fact]
    public void OpenPort_OpensAnExposedPortOnce()
    {
        var server = TestServers.Create("alpha", ports: ["ssh", "ftp"], requiredPorts: 2);

        Assert.True(server.OpenPort("ssh"));
        Assert.False(server.OpenPort("ssh"));
        Assert.False(server.OpenPort("http"));
        Assert.Equal(1, server.OpenPortCount);
        Assert.False(server.HasEnoughOpenPorts);
        Assert.True(server.OpenPort("ftp"));
        Assert.True(server.HasEnoughOpenPorts);
    }

    [Fact]
    public void OpenPorts_ListsThemInTheOrderOfThePorts()
    {
        var server = TestServers.Create("alpha", ports: ["ssh", "ftp", "http"], requiredPorts: 1);

        server.OpenPort("http");
        server.OpenPort("ssh");

        Assert.Equal(new[] { "ssh", "http" }, server.OpenPorts);
    }

    [Fact]
    public void Constructor_WithMoreRequiredPortsThanExposed_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => TestServers.Create("alpha", ports: ["ssh"], requiredPorts: 2));

    [Fact]
    public void Constructor_WithNegativeRequiredPorts_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => TestServers.Create("alpha", ports: ["ssh"], requiredPorts: -1));

    [Fact]
    public void Constructor_WithDuplicatePorts_Throws()
        => Assert.Throws<ArgumentException>(() => TestServers.Create("alpha", ports: ["ssh", "SSH"], requiredPorts: 1));

    [Fact]
    public void Constructor_WithAnOpenPortThatIsNotExposed_Throws()
        => Assert.Throws<ArgumentException>(() => TestServers.Create("alpha", ports: ["ssh"], requiredPorts: 1, openPorts: ["ftp"]));
}
