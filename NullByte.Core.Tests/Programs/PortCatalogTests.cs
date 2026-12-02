using NullByte.Core.Programs;
using NullByte.Core.World;

namespace NullByte.Core.Tests.Programs;

public sealed class PortCatalogTests
{
    [Fact]
    public void Every_port_is_opened_by_a_program_in_the_catalog()
    {
        foreach (var port in PortCatalog.All)
        {
            Assert.True(ProgramCatalog.TryGet(port.ProgramId, out var program), $"No program for the {port.Id} port.");
            Assert.Equal(ProgramCategory.ServerOperation, program!.Category);
        }
    }

    [Fact]
    public void Each_port_has_its_own_program()
        => Assert.Equal(PortCatalog.All.Count, PortCatalog.All.Select(port => port.ProgramId).Distinct().Count());

    [Fact]
    public void Port_ids_are_unique_and_lowercase()
    {
        var ids = PortCatalog.All.Select(port => port.Id).ToArray();

        Assert.Equal(ids.Length, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(ids, id => Assert.Equal(id.ToLowerInvariant(), id));
    }

    [Fact]
    public void Port_programs_get_more_expensive_in_the_order_of_the_catalog()
    {
        var prices = PortCatalog.All.Select(port => ProgramCatalog.TryGet(port.ProgramId, out var program) ? program!.Price : 0).ToArray();

        Assert.Equal(prices.Order().ToArray(), prices);
    }

    [Fact]
    public void The_shipped_network_only_uses_known_ports_and_can_always_be_opened()
    {
        var network = InitialGameStateFactory.Create().Network;

        foreach (var server in network.Servers)
        {
            Assert.All(server.Ports, id => Assert.True(PortCatalog.TryGet(id, out _), $"{server.Hostname} has the unknown port {id}."));
            Assert.InRange(server.RequiredPorts, 0, server.Ports.Count);
            Assert.Empty(server.OpenPorts);
        }
    }

    [Fact]
    public void The_shipped_network_requires_more_ports_as_servers_get_harder()
    {
        var servers = InitialGameStateFactory.Create().Network.Servers
            .OrderBy(server => server.RequiredHackingLevel)
            .ToArray();

        var required = servers.Select(server => server.RequiredPorts).ToArray();

        Assert.Equal(required.Order().ToArray(), required);
        Assert.True(required.Max() >= 1, "At least one server should need a port.");
    }

    [Fact]
    public void A_world_definition_with_an_unknown_port_is_rejected()
    {
        var json = """
        {
          "servers": [
            { "hostname": "home", "maximumMoney": 0, "startingMoney": 0, "baseDifficulty": 1, "minimumSecurity": 1,
              "startingSecurity": 1, "requiredHackingLevel": 1, "growthParameter": 1, "maximumRam": 8, "hasRootAccess": true,
              "ports": ["telnet"], "requiredPorts": 1 }
          ],
          "connections": []
        }
        """;

        Assert.Throws<InvalidDataException>(() => new NetworkLoader().Load(json));
    }

    [Fact]
    public void A_world_definition_loads_ports_and_the_number_required()
    {
        var json = """
        {
          "servers": [
            { "hostname": "home", "maximumMoney": 0, "startingMoney": 0, "baseDifficulty": 1, "minimumSecurity": 1,
              "startingSecurity": 1, "requiredHackingLevel": 1, "growthParameter": 1, "maximumRam": 8, "hasRootAccess": true,
              "ports": ["ssh", "http"], "requiredPorts": 1 }
          ],
          "connections": []
        }
        """;

        var server = new NetworkLoader().Load(json).GetServer("home");

        Assert.Equal(new[] { "ssh", "http" }, server.Ports);
        Assert.Equal(1, server.RequiredPorts);
    }
}
