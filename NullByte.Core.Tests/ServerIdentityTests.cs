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
        new(new ServerId(hostname), hostname, 0m, 0m, 1d, 1d, 0d, 1, 0d, ramGb, StartingRootAccess: true);

    [Fact]
    public void ServerId_InvalidValues_AreRejected()
    {
        Assert.Throws<ArgumentException>(() => new ServerId(""));
        Assert.Throws<ArgumentException>(() => new ServerId("   "));
        Assert.Throws<ArgumentException>(() => new ServerId(" home "));
        Assert.False(ServerId.TryCreate(null, out _));
        Assert.False(ServerId.TryCreate(" ", out _));
        Assert.False(ServerId.TryCreate("home ", out _));
        Assert.False(default(ServerId).IsValid);

        Assert.True(ServerId.TryCreate("home", out var id));
        Assert.Equal("home", id.Value);
        Assert.Equal("home", id.ToString());
        Assert.NotEqual(new ServerId("Home"), id);
    }

    [Fact]
    public void GameSetup_Validation_RejectsDuplicateIdsAndHostnamesMissingHomeAndDanglingReferences()
    {
        var starter = TestSetup.Starter;

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Servers = [.. starter.Servers, Server("duplicate") with { Id = new ServerId("home") }]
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
            HomeServerId = new ServerId("missing")
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(new ServerId("home"), new ServerId("missing"))]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(new ServerId("home"), new ServerId("home"))]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Connections = [.. starter.Connections, new NetworkLink(new ServerId("home"), new ServerId("n00dles"))]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Files = [.. starter.Files, new InitialFile(new ServerId("missing"), "a.txt", "a")]
        }).Validate());

        Assert.Throws<ArgumentException>(() => (starter with
        {
            Files = [.. starter.Files, new InitialFile(new ServerId("home"), "../escape.txt", "a")]
        }).Validate());
    }

    [Fact]
    public void GameSetup_Validation_AcceptsValidSetupWithExplicitIds()
    {
        TestSetup.Starter.Validate();
        Assert.Equal(new ServerId("home"), TestSetup.Starter.HomeServerId);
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
            HomeServerId = new ServerId("home")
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
