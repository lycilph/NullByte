using NullByte.Content;

namespace NullByte.Core.World;

/// <summary>
/// Bridges authored content-project network data to the runtime world model.
/// </summary>
public static class NetworkContentFactory
{
    public static NetworkDefinition LoadDefaultDefinition()
    {
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "Content");
        var project = ContentProjectSerializer.Load(contentRoot);
        var definition = project.NetworkDefinition
            ?? throw new InvalidDataException("The content project does not define a network.");

        return ToRuntimeDefinition(definition);
    }

    public static NetworkDefinition ToRuntimeDefinition(NetworkContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new NetworkDefinition
        {
            Servers = definition.Servers.Select(server => new ServerDefinition
            {
                Hostname = server.Hostname,
                MaximumMoney = server.MaximumMoney,
                StartingMoney = server.StartingMoney,
                BaseDifficulty = server.BaseDifficulty,
                MinimumSecurity = server.MinimumSecurity,
                StartingSecurity = server.StartingSecurity,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                MaximumRam = server.MaximumRam,
                HasRootAccess = server.HasRootAccess,
                Ports = server.Ports,
                RequiredPorts = server.RequiredPorts
            }).ToArray(),
            Connections = definition.Connections.Select(connection => new ConnectionDefinition
            {
                From = connection.From,
                To = connection.To
            }).ToArray()
        };
    }
}
