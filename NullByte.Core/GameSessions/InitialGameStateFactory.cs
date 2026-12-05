using NullByte.Core.Content;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.GameSessions;

/// <summary>
/// Creates initial runtime state from the selected authored content set.
/// </summary>
internal static class InitialGameStateFactory
{
    private const decimal StartingMoney = 1000m;

    public static GameState Create(DateTimeOffset createdAt, GameRuntimeContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var network = new Network();
        foreach (var definition in content.Servers)
        {
            network.AddServer(new Server(
                ServerId.New(),
                definition.Hostname,
                definition.StartingMoney,
                definition.MaximumMoney,
                definition.MinimumSecurity,
                definition.StartingSecurity,
                definition.MaximumRam,
                definition.HasRootAccess));
        }

        foreach (var connection in content.Connections)
        {
            var first = network.FindByHostname(connection.FromHostname)
                ?? throw new InvalidOperationException($"Authored connection references unknown server '{connection.FromHostname}'.");
            var second = network.FindByHostname(connection.ToHostname)
                ?? throw new InvalidOperationException($"Authored connection references unknown server '{connection.ToHostname}'.");
            network.Connect(first.Id, second.Id);
        }

        return new GameState(new Player(StartingMoney), network, createdAt);
    }
}
