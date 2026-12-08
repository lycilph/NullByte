using NullByte.Content.Network;
using NullByte.Content.Tests.Infrastructure;

namespace NullByte.Content.Tests;

public sealed class NetworkContentValidatorTests
{
    private readonly NetworkContentValidator _validator = new();

    [Fact]
    public void Validate_ValidNetwork_ReturnsNoErrors()
    {
        var network = NetworkContentFactory.CreateNetwork();

        var errors = _validator.Validate(network);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_RequiredHackingLevelIsZero_ReturnsValidationError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Servers = [NetworkContentFactory.CreateServer("home") with { RequiredHackingLevel = 0 }]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error =>
            error.Code == "value.positive" && error.Path == "servers[0].requiredHackingLevel");
    }

    [Fact]
    public void Validate_DuplicateHostnamesIgnoringCase_ReturnsDuplicateError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Servers =
            [
                NetworkContentFactory.CreateServer("home"),
                NetworkContentFactory.CreateServer("HOME")
            ],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.hostname.duplicate");
    }

    [Fact]
    public void Validate_StartingMoneyAboveMaximum_ReturnsRangeError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Servers = [NetworkContentFactory.CreateServer("home") with { MaximumMoney = 100, StartingMoney = 101 }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Path == "servers[0].startingMoney");
    }

    [Fact]
    public void Validate_RequiredPortsAboveExposedPortCount_ReturnsValidationError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Servers = [NetworkContentFactory.CreateServer("home") with { Ports = ["ssh"], RequiredPorts = 2 }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.requiredPorts.invalid");
    }

    [Fact]
    public void Validate_ConnectionToUnknownServer_ReturnsUnknownEndpointError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Connections = [new ConnectionContentDefinition { From = "home", To = "missing" }]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "connection.to.unknown");
    }

    [Fact]
    public void Validate_SelfConnection_ReturnsSelfConnectionError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Connections = [new ConnectionContentDefinition { From = "home", To = "home" }]
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "connection.self");
    }

    [Fact]
    public void Validate_ReverseOfExistingUndirectedConnection_ReturnsDuplicateError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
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
    public void Validate_DuplicatePortsIgnoringCase_ReturnsDuplicateError()
    {
        var network = NetworkContentFactory.CreateNetwork() with
        {
            Servers = [NetworkContentFactory.CreateServer("home") with { Ports = ["ssh", "SSH"] }],
            Connections = []
        };

        var errors = _validator.Validate(network);

        Assert.Contains(errors, error => error.Code == "server.port.duplicate");
    }
}
