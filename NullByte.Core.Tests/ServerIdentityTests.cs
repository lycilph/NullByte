using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class ServerIdentityTests
{
    private static ServerDefinition Server(string hostname, double ramGb = 8d) =>
        new(new ServerId(Guid.NewGuid()), hostname, 0m, 0m, 1d, 1d, 0d, 1, 0d, ramGb, StartingRootAccess: true);

    [Fact]
    public void ServerId_InvalidValues_AreRejected()
    {
        var guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var id = new ServerId(guid);

        Assert.Throws<ArgumentException>(() => new ServerId(Guid.Empty));
        Assert.Throws<ArgumentException>(() => new ServerId(""));
        Assert.Throws<ArgumentException>(() => new ServerId("   "));
        Assert.Throws<ArgumentException>(() => new ServerId("home"));
        Assert.Throws<ArgumentException>(() => new ServerId($" {guid:D} "));
        Assert.False(ServerId.TryCreate(Guid.Empty, out _));
        Assert.False(ServerId.TryCreate(null, out _));
        Assert.False(ServerId.TryCreate(" ", out _));
        Assert.False(ServerId.TryCreate("home", out _));
        Assert.False(ServerId.TryCreate($" {guid:D} ", out _));
        Assert.False(default(ServerId).IsValid);

        Assert.True(id.IsValid);
        Assert.Equal(guid, id.Value);
        Assert.Equal("11111111-1111-1111-1111-111111111111", id.ToString());
        Assert.True(ServerId.TryCreate(guid, out var fromGuid));
        Assert.Equal(id, fromGuid);
        Assert.True(ServerId.TryCreate($"{guid:D}", out var fromText));
        Assert.Equal(id, fromText);
        Assert.True(ServerId.TryParse($"{guid.ToString("D").ToUpperInvariant()}", out var upper));
        Assert.Equal(id, upper);
        Assert.NotEqual(new ServerId(Guid.Parse("11111111-1111-1111-1111-111111111112")), id);
    }

    [Fact]
    public void GameSetup_Validation_RejectsDuplicateIdsAndHostnamesMissingHomeAndDanglingReferences()
    {
        var starter = TestSetup.Starter;

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Servers = [.. starter.Servers, Server("duplicate") with { Id = TestSetup.HomeId }]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Servers = [.. starter.Servers, Server("HOME")]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Servers = [.. starter.Servers, new ServerDefinition(default, "bad", 0m, 0m, 1d, 1d, 0d, 1, 0d, 8d)]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            HomeServerId = TestSetup.MissingId
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(TestSetup.HomeId, TestSetup.MissingId)]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(TestSetup.HomeId, TestSetup.HomeId)]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(TestSetup.HomeId, TestSetup.N00dlesId)]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Files = [.. starter.Files, new InitialFile(TestSetup.MissingId, "a.txt", "a")]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Files = [.. starter.Files, new InitialFile(TestSetup.HomeId, "../escape.txt", "a")]
        }).Validate());
    }

    [Fact]
    public void GameSetup_Validation_AcceptsValidSetupWithExplicitIds()
    {
        TestSetup.Starter.Validate();
        Assert.Equal(TestSetup.HomeId, TestSetup.Starter.HomeServerId);
        Assert.All(TestSetup.Starter.Servers, server => Assert.True(server.Id.IsValid));
        Assert.All(TestSetup.Starter.Connections, link =>
        {
            Assert.True(link.From.IsValid);
            Assert.True(link.To.IsValid);
        });
        Assert.All(TestSetup.Starter.Files, file => Assert.True(file.ServerId.IsValid));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void GameSnapshot_UnsupportedVersions_AreRejected(int version)
    {
        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(new GameSnapshot { Version = version }));
    }

    [Fact]
    public void PurchaseCloudServerCommand_MissingHomeServer_RejectsWithoutMutation()
    {
        var setup = TestSetup.Starter with
        {
            Servers = TestSetup.Starter.Servers
                .Where(server => server.Id != TestSetup.Starter.HomeServerId)
                .ToImmutableArray(),
            Connections = [],
            Files = [],
            HomeServerId = TestSetup.HomeId
        };
        var state = new GameState(setup);
        var events = new List<GameEvent>();
        var context = new GameCommandContext(
            state,
            setup,
            GameClock.Start,
            events.Add,
            () => throw new NotSupportedException());

        var result = CloudServerHandlers.Handle(new PurchaseCloudServerCommand("cloud", 8), Actor.Terminal, context);

        Assert.False(result.IsSuccess);
        Assert.Equal("cloud-no-home-server", result.RejectionCode);
        Assert.Empty(events);
        Assert.DoesNotContain(state.Network.Servers, server => server.IsCloudServer);
    }
}
