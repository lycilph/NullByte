using NullByte.Core.Persistence;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class GameSaveSnapshotMapperTests
{
    [Fact]
    public void Capture_RecordsCompleteStateAndStableConnections()
    {
        var homeId = new ServerId(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        var remoteId = new ServerId(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0m, 0m, 1, 1, 8, true));
        network.AddServer(new Server(remoteId, "remote", 125m, 500m, 2, 3.5, 16));
        network.Connect(homeId, remoteId);
        var createdAt = DateTimeOffset.Parse("2026-12-01T10:15:00Z");
        var state = new GameState(new Player(9876m), network, createdAt);

        var snapshot = GameSaveSnapshotMapper.Capture(
            state,
            TimeSpan.FromMinutes(12),
            2.5,
            "nullbyte.test",
            "2.0.0");

        Assert.Equal(createdAt, snapshot.CreatedAt);
        Assert.Equal(9876m, snapshot.PlayerMoney);
        Assert.Equal(TimeSpan.FromMinutes(12), snapshot.ElapsedGameTime);
        Assert.Equal(2.5, snapshot.SpeedMultiplier);
        Assert.Equal("nullbyte.test", snapshot.ContentId);
        Assert.Equal("2.0.0", snapshot.ContentVersion);
        Assert.Equal(2, snapshot.Servers.Length);
        Assert.Equal(homeId.Value, snapshot.Servers[0].Id);
        Assert.Equal("home", snapshot.Servers[0].Hostname);
        Assert.True(snapshot.Servers[0].HasRootAccess);
        Assert.Equal(remoteId.Value, snapshot.Servers[1].Id);
        Assert.Equal(125m, snapshot.Servers[1].Money);
        Assert.Equal(500m, snapshot.Servers[1].MaximumMoney);
        Assert.Equal(2, snapshot.Servers[1].MinimumSecurity);
        Assert.Equal(3.5, snapshot.Servers[1].Security);
        Assert.Equal(16, snapshot.Servers[1].RamGb);
        Assert.Single(snapshot.Connections);
        Assert.Equal(new GameSaveConnectionSnapshot(homeId.Value, remoteId.Value), snapshot.Connections[0]);
    }

    [Fact]
    public void Restore_ReconstructsIndependentStateWithSameIdentityAndTopology()
    {
        var homeId = new ServerId(Guid.NewGuid());
        var remoteId = new ServerId(Guid.NewGuid());
        var snapshot = new GameSaveSnapshot(
            DateTimeOffset.UtcNow,
            250m,
            TimeSpan.FromSeconds(45),
            3,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId.Value, "home", 0, 0, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId.Value, "remote", 75, 1000, 2, 4, 32, false)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId.Value, remoteId.Value)),
            "nullbyte.default",
            "1.0.0");

        var restored = GameSaveSnapshotMapper.Restore(snapshot);

        Assert.Equal(250m, restored.Player.Money);
        Assert.Equal(snapshot.CreatedAt, restored.CreatedAt);
        Assert.Equal(2, restored.Network.Servers.Count);
        Assert.Equal(homeId, restored.Network.FindByHostname("home")!.Id);
        Assert.Equal(remoteId, restored.Network.FindByHostname("remote")!.Id);
        Assert.Equal(new[] { "remote" }, restored.Network.GetConnectedServers(homeId).Select(server => server.Hostname));
        Assert.Equal(75m, restored.Network.GetServer(remoteId).Money);
        Assert.Equal(4, restored.Network.GetServer(remoteId).Security);
        Assert.False(restored.Network.GetServer(remoteId).HasRootAccess);
    }

    [Fact]
    public void Restore_WhenConnectionReferencesUnknownServer_Throws()
    {
        var knownId = new ServerId(Guid.NewGuid());
        var missingId = new ServerId(Guid.NewGuid());
        var snapshot = new GameSaveSnapshot(
            DateTimeOffset.UtcNow,
            0,
            TimeSpan.Zero,
            1,
            ImmutableArray.Create(new GameSaveServerSnapshot(knownId.Value, "home", 0, 0, 1, 1, 8, true)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(knownId.Value, missingId.Value)),
            "nullbyte.default",
            "1.0.0");

        Assert.Throws<KeyNotFoundException>(() => GameSaveSnapshotMapper.Restore(snapshot));
    }

    [Fact]
    public void Restore_WhenClockValuesAreInvalid_Throws()
    {
        var snapshot = new GameSaveSnapshot(
            DateTimeOffset.UtcNow,
            0,
            TimeSpan.FromSeconds(-1),
            1,
            ImmutableArray<GameSaveServerSnapshot>.Empty,
            ImmutableArray<GameSaveConnectionSnapshot>.Empty,
            "nullbyte.default",
            "1.0.0");

        Assert.Throws<ArgumentOutOfRangeException>(() => GameSaveSnapshotMapper.Restore(snapshot));
    }
}
