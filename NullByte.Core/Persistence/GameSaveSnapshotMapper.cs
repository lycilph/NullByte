using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

/// <summary>
/// Maps between live Domain state and the immutable application-level save representation.
/// Callers are responsible for invoking these methods on the owning game thread.
/// </summary>
public static class GameSaveSnapshotMapper
{
    public static GameSaveSnapshot Capture(
        GameState state,
        TimeSpan elapsedGameTime,
        double speedMultiplier,
        string contentId,
        string contentVersion)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateClockValues(elapsedGameTime, speedMultiplier);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentVersion);

        var servers = state.Network.Servers
            .OrderBy(server => server.Id.Value)
            .Select(server => new GameSaveServerSnapshot(
                server.Id.Value,
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.MinimumSecurity,
                server.Security,
                server.RamGb,
                server.HasRootAccess))
            .ToImmutableArray();

        var connections = servers
            .SelectMany(server => state.Network.GetConnectedServers(new ServerId(server.Id))
                .Where(connected => server.Id.CompareTo(connected.Id.Value) < 0)
                .Select(connected => new GameSaveConnectionSnapshot(server.Id, connected.Id.Value)))
            .OrderBy(connection => connection.First)
            .ThenBy(connection => connection.Second)
            .ToImmutableArray();

        return new GameSaveSnapshot(
            state.CreatedAt,
            state.Player.Money,
            elapsedGameTime,
            speedMultiplier,
            servers,
            connections,
            contentId,
            contentVersion);
    }

    /// <summary>
    /// Reconstructs a new, independent Domain state. Domain constructors and network operations
    /// provide the final invariant checks; malformed snapshots fail before a session is replaced.
    /// </summary>
    public static GameState Restore(GameSaveSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidateClockValues(snapshot.ElapsedGameTime, snapshot.SpeedMultiplier);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentVersion);

        if (snapshot.PlayerMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(snapshot), "Player money cannot be negative.");

        if (snapshot.Servers.IsDefault)
            throw new ArgumentException("The server collection must be initialized.", nameof(snapshot));

        if (snapshot.Connections.IsDefault)
            throw new ArgumentException("The connection collection must be initialized.", nameof(snapshot));

        var network = new Network();
        foreach (var server in snapshot.Servers)
        {
            ArgumentNullException.ThrowIfNull(server);
            network.AddServer(new Server(
                new ServerId(server.Id),
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.MinimumSecurity,
                server.Security,
                server.RamGb,
                server.HasRootAccess));
        }

        foreach (var connection in snapshot.Connections)
        {
            if (connection.First == connection.Second)
                throw new ArgumentException("A server cannot connect to itself.", nameof(snapshot));

            network.Connect(new ServerId(connection.First), new ServerId(connection.Second));
        }

        return new GameState(new Player(snapshot.PlayerMoney), network, snapshot.CreatedAt);
    }

    private static void ValidateClockValues(TimeSpan elapsedGameTime, double speedMultiplier)
    {
        if (elapsedGameTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedGameTime), "Elapsed game time cannot be negative.");

        if (!double.IsFinite(speedMultiplier) || speedMultiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(speedMultiplier), "Speed multiplier must be finite and non-negative.");
    }
}
