using NullByte.Core.Domain;
using NullByte.Core.Programs;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Services;

public sealed class ServerActionsPortTests
{
    [Fact]
    public void OpenPort_WithTheProgram_OpensThePort()
    {
        var (world, target) = Create(ports: ["ssh", "ftp"], requiredPorts: 1);
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);

        var result = world.ServerActions.OpenPort(target.Hostname, "ssh");

        Assert.True(result.Succeeded);
        Assert.Equal("ssh", result.Port);
        Assert.True(target.IsPortOpen("ssh"));
        Assert.False(target.IsPortOpen("ftp"));
    }

    [Fact]
    public void OpenPort_IsNotCaseSensitive()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1);
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);

        Assert.True(world.ServerActions.OpenPort(target.Hostname, "SSH").Succeeded);
        Assert.True(target.IsPortOpen("ssh"));
    }

    [Fact]
    public void OpenPort_WithoutTheProgram_FailsAndNamesIt()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1);

        var result = world.ServerActions.OpenPort(target.Hostname, "ssh");

        Assert.False(result.Succeeded);
        Assert.Contains("BruteSSH", result.FailureMessage);
        Assert.False(target.IsPortOpen("ssh"));
    }

    [Fact]
    public void OpenPort_OnlyNeedsTheProgramForThatPort()
    {
        var (world, target) = Create(ports: ["ssh", "ftp"], requiredPorts: 1);
        world.Player.AddOwnedProgram(ProgramCatalog.FtpCrackId);

        Assert.False(world.ServerActions.OpenPort(target.Hostname, "ssh").Succeeded);
        Assert.True(world.ServerActions.OpenPort(target.Hostname, "ftp").Succeeded);
    }

    [Fact]
    public void OpenPort_ForAPortTheServerDoesNotExpose_Fails()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1);
        world.Player.AddOwnedProgram(ProgramCatalog.FtpCrackId);

        var result = world.ServerActions.OpenPort(target.Hostname, "ftp");

        Assert.False(result.Succeeded);
        Assert.Contains("no FTP port", result.FailureMessage);
    }

    [Fact]
    public void OpenPort_ForAnUnknownPort_Fails()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1);

        var result = world.ServerActions.OpenPort(target.Hostname, "telnet");

        Assert.False(result.Succeeded);
        Assert.Contains("Unknown port", result.FailureMessage);
    }

    [Fact]
    public void OpenPort_WhenAlreadyOpen_Fails()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1, openPorts: ["ssh"]);
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);

        var result = world.ServerActions.OpenPort(target.Hostname, "ssh");

        Assert.False(result.Succeeded);
        Assert.Contains("already open", result.FailureMessage);
    }

    [Fact]
    public void OpenPort_RaisesPortOpenedOnlyOnSuccess()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1);
        var opened = new List<(string Host, string Port)>();
        world.ServerActions.PortOpened += (host, port) => opened.Add((host, port));

        world.ServerActions.OpenPort(target.Hostname, "ssh");
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);
        world.ServerActions.OpenPort(target.Hostname, "ssh");

        var single = Assert.Single(opened);
        Assert.Equal(target.Hostname, single.Host);
        Assert.Equal("ssh", single.Port);
    }

    [Fact]
    public void OpenAvailablePorts_OpensOnlyThePortsTheProgramsCover()
    {
        var (world, target) = Create(ports: ["ssh", "ftp", "http"], requiredPorts: 2);
        world.Player.AddOwnedProgram(ProgramCatalog.BruteSshId);
        world.Player.AddOwnedProgram(ProgramCatalog.HttpWormId);

        var results = world.ServerActions.OpenAvailablePorts(target.Hostname);

        Assert.Equal(2, results.Count);
        Assert.True(target.IsPortOpen("ssh"));
        Assert.True(target.IsPortOpen("http"));
        Assert.False(target.IsPortOpen("ftp"));
    }

    [Fact]
    public void Nuke_WithTooFewOpenPorts_FailsAndSaysHowManyAreNeeded()
    {
        var (world, target) = Create(ports: ["ssh", "ftp"], requiredPorts: 2, openPorts: ["ssh"]);

        var result = world.ServerActions.Nuke(target.Hostname);

        Assert.False(result.Succeeded);
        Assert.False(target.HasRootAccess);
        Assert.Contains("required 2", result.FailureMessage);
        Assert.Contains("open 1", result.FailureMessage);
    }

    [Fact]
    public void Nuke_WithEnoughOpenPorts_GrantsRootAccess()
    {
        var (world, target) = Create(ports: ["ssh", "ftp", "http"], requiredPorts: 2, openPorts: ["ssh", "http"]);

        var result = world.ServerActions.Nuke(target.Hostname);

        Assert.True(result.Succeeded);
        Assert.True(target.HasRootAccess);
    }

    [Fact]
    public void Nuke_WithNoPortsRequired_StillOnlyNeedsTheHackingLevel()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 0);

        Assert.True(world.ServerActions.Nuke(target.Hostname).Succeeded);
    }

    [Fact]
    public void Nuke_ChecksTheHackingLevelBeforeThePorts()
    {
        var (world, target) = Create(ports: ["ssh"], requiredPorts: 1, requiredHackingLevel: 50);

        var result = world.ServerActions.Nuke(target.Hostname);

        Assert.False(result.Succeeded);
        Assert.Contains("hacking level", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static (CoreTestWorld World, Server Target) Create(
        string[] ports,
        int requiredPorts,
        string[]? openPorts = null,
        int requiredHackingLevel = 1)
    {
        var target = TestServers.Create(
            "target",
            requiredHackingLevel: requiredHackingLevel,
            ports: ports,
            requiredPorts: requiredPorts,
            openPorts: openPorts);

        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            HackingLevel = 10,
            Servers = [TestServers.Home(), target]
        });

        return (world, target);
    }
}
