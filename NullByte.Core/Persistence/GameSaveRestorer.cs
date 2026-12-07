using System.Collections.Immutable;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Persistence;

/// <summary>
/// Reconstructs fresh domain state from a validated, version-independent save snapshot.
/// </summary>
public sealed class GameSaveRestorer
{
    private const string LegacyContentId = "legacy.unknown";
    private const string LegacyContentVersion = "unknown";

    public RestoredGameState Restore(
        GameSaveSnapshot snapshot,
        string expectedContentId,
        string expectedContentVersion)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedContentVersion);

        ValidateContentIdentity(snapshot, expectedContentId, expectedContentVersion);
        ValidateCollections(snapshot);

        try
        {
            var player = new Player(snapshot.PlayerMoney);
            var network = new Network();

            foreach (var serverSnapshot in snapshot.Servers)
            {
                network.AddServer(new Server(
                    new ServerId(serverSnapshot.Id),
                    serverSnapshot.Hostname,
                    serverSnapshot.Money,
                    serverSnapshot.MaximumMoney,
                    serverSnapshot.MinimumSecurity,
                    serverSnapshot.Security,
                    serverSnapshot.RamGb,
                    serverSnapshot.HasRootAccess));
            }

            foreach (var connection in snapshot.Connections)
            {
                network.Connect(
                    new ServerId(connection.First),
                    new ServerId(connection.Second));
            }

            var state = new GameState(player, network, snapshot.CreatedAt);
            var clock = new GameClockRestoreState(
                snapshot.SimulationTime,
                snapshot.AccumulatedTime,
                snapshot.SimulationTick,
                snapshot.SpeedMultiplier);

            return new RestoredGameState(state, clock);
        }
        catch (GameSaveRestoreException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is ArgumentException or
            InvalidOperationException or
            KeyNotFoundException or
            OverflowException)
        {
            throw new GameSaveRestoreException(
                "The save contains game state that cannot be reconstructed.",
                exception);
        }
    }

    private static void ValidateContentIdentity(
        GameSaveSnapshot snapshot,
        string expectedContentId,
        string expectedContentVersion)
    {
        if (string.Equals(snapshot.ContentId, LegacyContentId, StringComparison.Ordinal) &&
            string.Equals(snapshot.ContentVersion, LegacyContentVersion, StringComparison.Ordinal))
        {
            return;
        }

        if (!string.Equals(snapshot.ContentId, expectedContentId, StringComparison.Ordinal) ||
            !string.Equals(snapshot.ContentVersion, expectedContentVersion, StringComparison.Ordinal))
        {
            throw new GameSaveRestoreException(
                $"The save targets content '{snapshot.ContentId}' version '{snapshot.ContentVersion}', " +
                $"but the active content is '{expectedContentId}' version '{expectedContentVersion}'.");
        }
    }

    private static void ValidateCollections(GameSaveSnapshot snapshot)
    {
        if (snapshot.Servers.IsDefault)
            throw new GameSaveRestoreException("The save does not contain a valid server collection.");

        if (snapshot.Connections.IsDefault)
            throw new GameSaveRestoreException("The save does not contain a valid connection collection.");

        if (snapshot.Servers.Any(server => server is null))
            throw new GameSaveRestoreException("The save contains a missing server entry.");

        if (snapshot.Connections.Any(connection => connection is null))
            throw new GameSaveRestoreException("The save contains a missing connection entry.");
    }
}
