using NullByte.Content.Network;

namespace NullByte.Content.Tests;

public sealed class NetworkContentValidatorTests
{
    private readonly NetworkContentValidator _validator = new();

    [Fact]
    public void ValidNetwork_HasNoErrors()
    {
        var network = CreateNetwork();

        var errors = _validator.Validate(network);

        Assert.Empty(errors);
    }

    [Fact]
    public void DuplicateHostnames_AreRejectedIgnoringCase()
    {
        var network = CreateNetwork() with
        {
            Servers =
            [
                CreateServer("home"),
                CreateServer("HOME")
            ],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.hostname.duplicate");
    }

    [Fact]
    public void StartingMoneyAboveMaximum_IsRejected()
    {
        var network = CreateNetwork() with
        {
            Servers = [CreateServer("home") with { MaximumMoney = 100, StartingMoney = 101 }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Path == "servers[0].startingMoney");
    }

    [Fact]
    public void RequiredPortsAboveExposedPortCount_AreRejected()
    {
        var network = CreateNetwork() with
        {
            Servers = [CreateServer("home") with { Ports = ["ssh"], RequiredPorts = 2 }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.requiredPorts.invalid");
    }

    [Fact]
    public void ConnectionToUnknownServer_IsRejected()
    {
        var network = CreateNetwork() with
        {
            Connections = [new ConnectionContentDefinition { From = "home", To = "missing" }]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "connection.to.unknown");
    }

    [Fact]
    public void SelfConnection_IsRejected()
    {
        var network = CreateNetwork() with
        {
            Connections = [new ConnectionContentDefinition { From = "home", To = "home" }]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "connection.self");
    }

    [Fact]
    public void ReverseOfExistingConnection_IsRejectedAsDuplicate()
    {
        var network = CreateNetwork() with
        {
            Connections =
            [
                new ConnectionContentDefinition { From = "home", To = "n00dles" },
                new ConnectionContentDefinition { From = "n00dles", To = "home" }
            ]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "connection.duplicate");
    }

    [Fact]
    public void DuplicatePorts_AreRejectedIgnoringCase()
    {
        var network = CreateNetwork() with
        {
            Servers = [CreateServer("home") with { Ports = ["ssh", "SSH"] }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.port.duplicate");
    }

    private static NetworkContentDefinition CreateNetwork() => new()
    {
        Servers = [CreateServer("home"), CreateServer("n00dles")],
        Connections = [new ConnectionContentDefinition { From = "home", To = "n00dles" }]
    };

    private static ServerContentDefinition CreateServer(string hostname) => new()
    {
        Hostname = hostname,
        MaximumMoney = 100,
        StartingMoney = 50,
        BaseDifficulty = 1,
        MinimumSecurity = 1,
        StartingSecurity = 1,
        RequiredHackingLevel = 0,
        GrowthParameter = 1,
        MaximumRam = 8,
        Ports = [],
        RequiredPorts = 0
    };
}
