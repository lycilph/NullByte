using NSubstitute;
using NullByte.Core.Domain;
using NullByte.Core.Programs;
using NullByte.Core.Scripting;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Scripting;

public sealed class NullByteApiPortTests
{
    [Fact]
    public void OpenPort_OpensAPortOnTheScriptsHost()
    {
        var (world, target) = Create();
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);
        var api = CreateApi(world, target.Hostname);

        var result = api.OpenPort("ssh");

        Assert.True(result.Succeeded);
        Assert.True(target.IsPortOpen("ssh"));
    }

    [Fact]
    public void OpenPort_CanTargetAnotherServer()
    {
        var (world, target) = Create();
        world.Player.AddOwnedProgram(ProgramCatalog.FtpCrackId);
        var api = CreateApi(world, TestServers.HomeHostname);

        Assert.True(api.OpenPort("ftp", target.Hostname).Succeeded);
        Assert.True(target.IsPortOpen("ftp"));
    }

    [Fact]
    public void OpenPort_WithoutTheProgram_ReportsFailure()
    {
        var (world, target) = Create();
        var api = CreateApi(world, target.Hostname);

        var result = api.OpenPort("ssh");

        Assert.False(result.Succeeded);
        Assert.False(target.IsPortOpen("ssh"));
    }

    [Fact]
    public void OpenPort_NeedsTheRootAccessCapability()
    {
        var (world, target) = Create();
        world.State.Narrative.Mode = NarrativeProgressionMode.Tutorial;
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);
        var api = CreateApi(world, target.Hostname);

        Assert.ThrowsAny<Exception>(() => api.OpenPort("ssh"));
        Assert.False(target.IsPortOpen("ssh"));
    }

    [Fact]
    public void GetServerNumPortsRequired_ReturnsTheServersRequirement()
    {
        var (world, target) = Create();
        var api = CreateApi(world, TestServers.HomeHostname);

        Assert.Equal(2, api.GetServerNumPortsRequired(target.Hostname));
    }

    [Fact]
    public void GetServerPorts_ListsEachPortWithItsState()
    {
        var (world, target) = Create();
        target.OpenPort("ftp");
        var api = CreateApi(world, TestServers.HomeHostname);

        var ports = api.GetServerPorts(target.Hostname);

        Assert.Equal(new[] { "ssh", "ftp", "http" }, ports.Select(port => port.Id));
        Assert.Equal(new[] { false, true, false }, ports.Select(port => port.IsOpen));
        Assert.Equal("SSH", ports[0].Name);
        Assert.Equal(22, ports[0].Number);
    }

    private static (CoreTestWorld World, Server Target) Create()
    {
        var target = TestServers.Create("target", ports: ["ssh", "ftp", "http"], requiredPorts: 2);

        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            Servers = [TestServers.Home(), target]
        });

        return (world, target);
    }

    private static NullByteApi CreateApi(CoreTestWorld world, string hostname)
        => world.CreateApi(Substitute.For<IScriptOperations>(), hostname, 1, TestContext.Current.CancellationToken);
}
