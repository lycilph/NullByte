using NullByte.Content.Network;

namespace NullByte.Content.Tests.Infrastructure;

public static class NetworkContentFactory
{
    public static NetworkContentDefinition CreateNetwork() => new()
    {
        Servers = [CreateServer("home"), CreateServer("n00dles")],
        Connections = [new ConnectionDefinition { From = "home", To = "n00dles" }]
    };

    public static ServerDefinition CreateServer(string hostname) => new()
    {
        Hostname = hostname,
        MaximumMoney = 100,
        StartingMoney = 50,
        BaseDifficulty = 1,
        MinimumSecurity = 1,
        StartingSecurity = 1,
        RequiredHackingLevel = 1,
        GrowthParameter = 1,
        MaximumRam = 8,
        IsHomeServer = string.Equals(hostname, "home", StringComparison.OrdinalIgnoreCase),
        Ports = [],
        RequiredPorts = 0
    };
}
