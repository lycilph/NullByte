using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Domain;

namespace NullByte.ConsoleUI.Tests.Commands;

public sealed class OpenPortCommandTests
{
    [Fact]
    public async Task Openport_without_the_program_says_which_program_is_needed()
    {
        var (harness, target) = CreateHarness();

        var lines = await harness.RunAndCaptureAsync("openport ssh");

        Assert.Contains(lines, line => line.Contains("BruteSSH"));
        Assert.False(target.IsPortOpen("ssh"));
    }

    [Fact]
    public async Task Openport_opens_the_port_once_the_program_is_bought()
    {
        var (harness, target) = CreateHarness();
        await harness.RunAsync("darkweb buy brute-ssh");

        var lines = await harness.RunAndCaptureAsync("openport ssh");

        Assert.Contains(lines, line => line.Contains("Opened the SSH port on target"));
        Assert.True(target.IsPortOpen("ssh"));
    }

    [Fact]
    public async Task Openport_all_opens_what_the_programs_cover_and_names_what_is_left()
    {
        var (harness, target) = CreateHarness();
        await harness.RunAsync("darkweb buy brute-ssh");

        var lines = await harness.RunAndCaptureAsync("openport all");

        Assert.Contains(lines, line => line.Contains("Opened the SSH port"));
        Assert.Contains(lines, line => line.Contains("Still closed") && line.Contains("FTP") && line.Contains("HTTP"));
        Assert.True(target.IsPortOpen("ssh"));
        Assert.False(target.IsPortOpen("ftp"));
    }

    [Fact]
    public async Task Openport_requires_exactly_one_argument()
    {
        var (harness, target) = CreateHarness();

        await harness.RunAsync("openport");

        Assert.Empty(target.OpenPorts);
    }

    [Fact]
    public async Task Nuke_needs_the_required_ports_to_be_open_first()
    {
        var (harness, target) = CreateHarness();

        var refused = await harness.RunAndCaptureAsync("nuke");
        Assert.Contains(refused, line => line.Contains("not enough open ports"));
        Assert.False(target.HasRootAccess);

        await harness.RunAsync("darkweb buy brute-ssh");
        await harness.RunAsync("darkweb buy ftp-crack");
        await harness.RunAsync("openport all");

        var accepted = await harness.RunAndCaptureAsync("nuke");
        Assert.Contains(accepted, line => line.Contains("Root access gained on target"));
        Assert.True(target.HasRootAccess);
    }

    private static (ConsoleTestHarness Harness, Server Target) CreateHarness()
    {
        var home = TestGameFactory.CreateServer("home");
        var target = new Server(
            "target", 0, 0, 1, 1, 1, 1, 0, 8,
            ports: ["ssh", "ftp", "http"],
            requiredPorts: 2);
        var network = TestGameFactory.CreateNetwork(home, target);
        network.Connect("home", "target");

        var state = new GameState(new Player(home.Id, startingMoney: 100_000), network);
        var harness = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions { State = state });

        harness.Session.Services.Network.Scan("home");
        Assert.True(harness.Session.Services.Network.Connect("target").Succeeded);

        return (harness, target);
    }
}
