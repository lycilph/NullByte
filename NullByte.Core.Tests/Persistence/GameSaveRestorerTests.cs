using System.Collections.Immutable;
using NullByte.Core.Persistence;

namespace NullByte.Core.Tests.Persistence;

public sealed class GameSaveRestorerTests
{
    private static readonly Guid homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Restore_ValidSnapshot_ReconstructsDomainStateAndClock()
    {
        var createdAt = DateTimeOffset.Parse("2026-12-01T10:15:00+01:00");
        var snapshot = CreateSnapshot() with { CreatedAt = createdAt };

        var restored = new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(createdAt, restored.State.CreatedAt);
        Assert.Equal(1234.50m, restored.State.Player.Money);
        Assert.Equal(2, restored.State.Network.Servers.Count);
        var home = restored.State.Network.GetServer(new(homeId));
        var remote = restored.State.Network.GetServer(new(remoteId));
        Assert.Equal("home", home.Hostname);
        Assert.Equal(0m, home.Money);
        Assert.Equal(100m, remote.Money);
        Assert.True(home.HasRootAccess);
        Assert.False(remote.HasRootAccess);
        Assert.Equal(remoteId, Assert.Single(restored.State.Network.GetConnectedServers(new(homeId))).Id.Value);

        Assert.Equal(TimeSpan.FromMinutes(11), restored.Clock.SimulationTime);
        Assert.Equal(TimeSpan.FromMinutes(1), restored.Clock.AccumulatedTime);
        Assert.Equal(1440, restored.Clock.SimulationTick);
        Assert.Equal(2, restored.Clock.SpeedMultiplier);
    }

    [Fact]
    public void Restore_LegacyUnknownContentIdentity_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            ContentId = "legacy.unknown",
            ContentVersion = "unknown"
        };

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("targets content", exception.Message);
    }

    [Fact]
    public void Restore_DifferentContentIdentity_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "2.0.0" };

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("targets content", exception.Message);
    }

    [Fact]
    public void Restore_NegativePlayerMoney_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { PlayerMoney = -1m };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_DuplicateServerIds_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            Servers = ImmutableArray.Create(
                CreateServer(homeId, "home"),
                CreateServer(homeId, "remote"))
        };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_ConnectionReferencesUnknownServer_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            Connections = ImmutableArray.Create(
                new GameSaveConnectionSnapshot(homeId, Guid.NewGuid()))
        };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_InvalidClockState_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { SpeedMultiplier = double.NaN };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer().Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    private static GameSaveSnapshot CreateSnapshot() =>
        new(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1234.50m,
            TimeSpan.FromMinutes(11),
            TimeSpan.FromMinutes(1),
            1440,
            2,
            ImmutableArray.Create(
                CreateServer(homeId, "home") with { Money = 0m, MaximumMoney = 0m, HasRootAccess = true },
                CreateServer(remoteId, "remote")),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default",
            "1.0.0");

    private static GameSaveServerSnapshot CreateServer(Guid id, string hostname) =>
        new(id, hostname, 100m, 500m, 2, 3, 16, false);
}
