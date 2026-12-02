using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Services;

public sealed class NetworkServicePortTests
{
    [Fact]
    public async Task AnalyzeAsync_ReportsThePortsAndTheNumberRequired()
    {
        var target = TestServers.Create("target", ports: ["ssh", "http"], requiredPorts: 1, openPorts: ["http"]);
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { Servers = [TestServers.Home(), target] });
        world.NetworkService.Scan(TestServers.HomeHostname);

        var analysis = world.NetworkService.AnalyzeAsync(target.Hostname, TestContext.Current.CancellationToken);
        world.CompleteScheduledAction();
        var result = await analysis;

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.RequiredPorts);
        Assert.Equal(1, result.OpenPortCount);
        Assert.Equal(new[] { "ssh", "http" }, result.Ports.Select(port => port.Id));
        Assert.Equal(new[] { false, true }, result.Ports.Select(port => port.IsOpen));
    }
}
