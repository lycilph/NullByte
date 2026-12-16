using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NullByte.Core.Integrations;
using NullByte.Infrastructure.Integrations;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Integrations;

public sealed class WebSocketExternalIntegrationHostTests
{
    [Fact]
    public async Task StartStopAsync_WhenHostIsRunning_StopsAndRemovesDiscoveryDocument()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);

        await host.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Running, host.Status.State);
        Assert.True(File.Exists(discoveryPath));

        await host.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Stopped, host.Status.State);
        Assert.False(File.Exists(discoveryPath));
    }

    [Fact]
    public async Task StartAsync_WhenAnotherHostOwnsDiscoveryLock_RejectsSecondHost()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var firstHost = new WebSocketExternalIntegrationHost(discoveryPath);
        await using var secondHost = new WebSocketExternalIntegrationHost(discoveryPath);

        await firstHost.StartAsync(TestContext.Current.CancellationToken);
        var firstDiscovery = await ReadDiscoveryAsync(discoveryPath);

        await Assert.ThrowsAsync<IOException>(() =>
            secondHost.StartAsync(TestContext.Current.CancellationToken));

        var discoveryWhileLocked = await ReadDiscoveryAsync(discoveryPath);
        Assert.Equal(firstDiscovery.InstanceId, discoveryWhileLocked.InstanceId);
        Assert.Equal(IntegrationHostState.Running, firstHost.Status.State);
        Assert.Equal(IntegrationHostState.Faulted, secondHost.Status.State);

        await firstHost.StopAsync(TestContext.Current.CancellationToken);
        await secondHost.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Running, secondHost.Status.State);
    }

    [Fact]
    public async Task StartAsync_WhenAlreadyRunning_IsIdempotent()
    {
        using var directory = new TemporaryDirectory();
        await using var host = new WebSocketExternalIntegrationHost(directory.GetFilePath("integration.json"));

        await host.StartAsync(TestContext.Current.CancellationToken);
        var endpoint = host.Status.Endpoint;

        await host.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Running, host.Status.State);
        Assert.Equal(endpoint, host.Status.Endpoint);
    }

    [Fact]
    public async Task RestartAsync_CreatesFreshEndpointCredentialAndInstance()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);

        await host.StartAsync(TestContext.Current.CancellationToken);
        var first = await ReadDiscoveryAsync(discoveryPath);

        await host.RestartAsync(TestContext.Current.CancellationToken);
        var second = await ReadDiscoveryAsync(discoveryPath);

        Assert.Equal(IntegrationHostState.Running, host.Status.State);
        Assert.NotEqual(first.InstanceId, second.InstanceId);
        Assert.NotEqual(first.Token, second.Token);
    }

    [Fact]
    public async Task StopAsync_WhenClientIsConnected_ClosesSessionAndRemovesDiscovery()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        await host.StopAsync(TestContext.Current.CancellationToken);

        var receiveBuffer = new byte[1];
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            client.ReceiveAsync(new ArraySegment<byte>(receiveBuffer), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(discoveryPath));
    }

    [Fact]
    public async Task WebSocket_WhenAnotherClientIsConnected_RejectsAdditionalSession()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var firstClient = new ClientWebSocket();
        firstClient.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await firstClient.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        using var secondClient = new ClientWebSocket();
        secondClient.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            secondClient.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken));
    }


    [Fact]
    public async Task WebSocket_WhenProtocolMajorIsUnsupported_RejectsInitialization()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        await SendAsync(client, """{"requestId":"init-bad","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":2,"minor":0}}}""");
        using var response = await ReceiveAsync(client);

        Assert.Equal("init-bad", response.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("protocol-version-unsupported", response.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task WebSocket_WhenAuthenticated_InitializesProtocolAndRespondsToPing()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        await SendAsync(client, """{"requestId":"init-1","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":0}}}""");
        using var initialize = await ReceiveAsync(client);
        Assert.Equal("init-1", initialize.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("nullbyte.external", initialize.RootElement.GetProperty("result").GetProperty("protocolId").GetString());

        await SendAsync(client, """{"requestId":"ping-1","method":"ping"}""");
        using var ping = await ReceiveAsync(client);
        Assert.Equal("ping-1", ping.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("ok", ping.RootElement.GetProperty("result").GetProperty("status").GetString());
    }

    [Fact]
    public async Task WebSocket_WhenCredentialIsInvalid_RejectsConnection()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", "Bearer invalid");
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken));
    }

    private static async Task<DiscoveryData> ReadDiscoveryAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<DiscoveryData>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Discovery document was empty.");
    }

    private static Task SendAsync(ClientWebSocket client, string message) =>
        client.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, TestContext.Current.CancellationToken);

    private static async Task<JsonDocument> ReceiveAsync(ClientWebSocket client)
    {
        var buffer = new byte[4096];
        var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), TestContext.Current.CancellationToken);
        return JsonDocument.Parse(buffer.AsMemory(0, result.Count));
    }

    private sealed record DiscoveryData(
        string ProtocolId,
        int ProtocolMajor,
        int ProtocolMinor,
        string Endpoint,
        string Token,
        string InstanceId,
        int ProcessId,
        string ProcessStartTime);
}
