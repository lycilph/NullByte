using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Domain;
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
    public async Task StartAsync_WhenStaleDiscoveryDocumentExists_ReplacesItWithCurrentInstance()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await File.WriteAllTextAsync(discoveryPath, """{"instanceId":"stale-instance","token":"stale-token"}""", TestContext.Current.CancellationToken);
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);

        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        Assert.NotEqual("stale-instance", discovery.InstanceId);
        Assert.NotEqual("stale-token", discovery.Token);
    }

    [Fact]
    public async Task StartAsync_OnUnix_RestrictsDiscoveryDirectoryAndFilesToCurrentUser()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);

        await host.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(directory.Path));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(discoveryPath));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode($"{discoveryPath}.lock"));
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
    public async Task StopAsync_WhenClientHandshakeIsIncomplete_CancelsPendingConnection()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        var endpoint = new Uri(discovery.Endpoint);
        using var client = new TcpClient();
        await client.ConnectAsync(System.Net.IPAddress.Loopback, endpoint.Port, TestContext.Current.CancellationToken);
        await client.GetStream().WriteAsync(
            Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n"),
            TestContext.Current.CancellationToken);

        await host.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Stopped, host.Status.State);
        Assert.False(File.Exists(discoveryPath));

        await host.StartAsync(TestContext.Current.CancellationToken);
        Assert.Equal(IntegrationHostState.Running, host.Status.State);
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
    public async Task WebSocket_WhenScriptRunIsRequested_DispatchesWithIntegrationActor()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":3}}}""");
        using var initialize = await ReceiveAsync(client);
        Assert.Contains("scripts.run", initialize.RootElement.GetProperty("result").GetProperty("capabilities")
            .EnumerateArray().Select(value => value.GetString()));

        var serverId = Guid.NewGuid();
        await SendAsync(client, "{\"requestId\":\"run-1\",\"method\":\"scripts.run\",\"params\":{\"serverId\":\"" + serverId + "\",\"fileName\":\"scripts/main.cx\",\"arguments\":[\"hello\",\"world\"]}}");
        using var response = await ReceiveAsync(client);

        Assert.Equal("run-1", response.RootElement.GetProperty("requestId").GetString());
        Assert.True(response.RootElement.GetProperty("result").GetProperty("succeeded").GetBoolean());
        Assert.Equal(123, response.RootElement.GetProperty("result").GetProperty("pid").GetInt32());
        Assert.Equal(serverId, application.LastRunServerId);
        Assert.Equal("scripts/main.cx", application.LastRunFileName);
        Assert.Equal(["hello", "world"], application.LastRunArguments);
        Assert.Equal(ActorKind.Integration, application.LastActor?.Kind);
        Assert.Equal("error", response.RootElement.GetProperty("result").GetProperty("diagnostics")[0].GetProperty("severity").GetString());
    }

    [Fact]
    public async Task WebSocket_WhenFileReadIsRequested_DispatchesWithIntegrationActor()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":0}}}""");
        using var initialize = await ReceiveAsync(client);
        var initialization = initialize.RootElement.GetProperty("result");
        Assert.Equal("nullbyte.external", initialization.GetProperty("protocolId").GetString());
        Assert.True(initialization.GetProperty("gameReady").GetBoolean());
        var capabilities = initialization.GetProperty("capabilities").EnumerateArray()
            .Select(value => value.GetString()).ToArray();
        Assert.Contains("files.read", capabilities);
        Assert.DoesNotContain("language.diagnostics", capabilities);
        Assert.DoesNotContain("files.changed", capabilities);

        await SendAsync(client, """{"requestId":"servers-1","method":"servers.list"}""");
        using var servers = await ReceiveAsync(client);
        Assert.Equal("servers-1", servers.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("home", servers.RootElement.GetProperty("result").GetProperty("servers")[0].GetProperty("hostname").GetString());

        var serverId = Guid.NewGuid();
        await SendAsync(client, "{\"requestId\":\"read-1\",\"method\":\"files.read\",\"params\":{\"serverId\":\"" + serverId + "\",\"path\":\"scripts/main.cs\"}}");
        using var response = await ReceiveAsync(client);

        Assert.Equal("read-1", response.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("fake content", response.RootElement.GetProperty("result").GetProperty("content").GetString());
        Assert.NotNull(application.LastActor);
        Assert.Equal(ActorKind.Integration, application.LastActor!.Value.Kind);
        Assert.StartsWith("session-", application.LastActor.Value.Id);
    }

    [Fact]
    public async Task WebSocket_WhenDiagnosticsAreRequested_ReturnsStructuredSourceDiagnostics()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":2}}}""");
        using var initialize = await ReceiveAsync(client);
        Assert.Contains(
            "language.diagnostics",
            initialize.RootElement.GetProperty("result").GetProperty("capabilities")
                .EnumerateArray().Select(value => value.GetString()));

        var serverId = Guid.NewGuid();
        await SendAsync(client,
            "{\"requestId\":\"diagnostics-1\",\"method\":\"language.diagnostics\",\"params\":{\"serverId\":\"" +
            serverId + "\",\"documentId\":\"nullbyte:/home/main.cx\",\"fileName\":\"main.cx\",\"sourceText\":\"var value = missing;\",\"documentVersion\":4,\"openDocuments\":[]}}");
        using var response = await ReceiveAsync(client);

        Assert.Equal("diagnostics-1", response.RootElement.GetProperty("requestId").GetString());
        var diagnostic = Assert.Single(response.RootElement.GetProperty("result").EnumerateArray());
        Assert.Equal("CS0103", diagnostic.GetProperty("id").GetString());
        Assert.Equal("error", diagnostic.GetProperty("severity").GetString());
        Assert.Equal(1, diagnostic.GetProperty("line").GetInt32());
        Assert.Equal(13, diagnostic.GetProperty("column").GetInt32());
        Assert.Equal(20, diagnostic.GetProperty("endColumn").GetInt32());
    }

    [Fact]
    public async Task WebSocket_WhenRamCostIsRequested_ReturnsStaticCostAndAnalysisDiagnostics()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":3}}}""");
        using var initialize = await ReceiveAsync(client);
        Assert.Contains(
            "language.ramCost",
            initialize.RootElement.GetProperty("result").GetProperty("capabilities")
                .EnumerateArray().Select(value => value.GetString()));

        var serverId = Guid.NewGuid();
        await SendAsync(client,
            "{\"requestId\":\"ram-cost-1\",\"method\":\"language.ramCost\",\"params\":{\"serverId\":\"" +
            serverId + "\",\"documentId\":\"nullbyte:/home/main.cx\",\"fileName\":\"main.cx\",\"sourceText\":\"await nb.Server.HackAsync();\",\"documentVersion\":4,\"openDocuments\":[]}}");
        using var response = await ReceiveAsync(client);

        Assert.Equal("ram-cost-1", response.RootElement.GetProperty("requestId").GetString());
        var result = response.RootElement.GetProperty("result");
        Assert.Equal(3.3, result.GetProperty("totalGb").GetDouble(), precision: 6);
        Assert.Contains(result.GetProperty("breakdown").EnumerateArray(),
            item => item.GetProperty("label").GetString() == "Server.HackAsync()");
        Assert.Equal(ActorKind.Integration, application.LastActor?.Kind);
    }

    [Fact]
    public async Task WebSocket_WhenProtocol13ClientRequestsFilesystemMutation_AdvertisesAndRoutesOperation()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":3}}}""");
        using var initialize = await ReceiveAsync(client);
        var capabilities = initialize.RootElement.GetProperty("result").GetProperty("capabilities")
            .EnumerateArray().Select(value => value.GetString()).ToArray();
        Assert.Contains("files.createDirectory", capabilities);
        Assert.Contains("files.delete", capabilities);
        Assert.Contains("files.rename", capabilities);

        var serverId = Guid.NewGuid();
        await SendAsync(client,
            "{\"requestId\":\"create-dir\",\"method\":\"files.createDirectory\",\"params\":{\"serverId\":\"" +
            serverId + "\",\"path\":\"scripts\"}}");
        using var response = await ReceiveAsync(client);

        Assert.Equal("create-dir", response.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("scripts", response.RootElement.GetProperty("result").GetProperty("path").GetString());
        Assert.Equal(ActorKind.Integration, application.LastActor?.Kind);
    }

    [Fact]
    public async Task WebSocket_WhenGamePublishesFileChange_SendsNotificationToInitializedClient()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":1}}}""");
        using var initialize = await ReceiveAsync(client);

        var serverId = Guid.NewGuid();
        application.Publish(new FileChangedEvent(12, serverId, "home", "scripts/main.cs", "changed", false));

        using var notification = await ReceiveAsync(client);
        Assert.Equal("files.changed", notification.RootElement.GetProperty("method").GetString());
        var parameters = notification.RootElement.GetProperty("params");
        Assert.Equal(12, parameters.GetProperty("sequence").GetInt64());
        Assert.Equal(serverId, parameters.GetProperty("serverId").GetGuid());
        Assert.Equal("scripts/main.cs", parameters.GetProperty("path").GetString());
        Assert.Equal("changed", parameters.GetProperty("kind").GetString());
        Assert.False(parameters.GetProperty("isDirectory").GetBoolean());
    }

    [Fact]
    public async Task WebSocket_WhenGameSessionIsReplaced_SendsWorkspaceResetNotification()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication();
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":1}}}""");
        using var initialize = await ReceiveAsync(client);

        application.PublishSessionChanged();

        using var notification = await ReceiveAsync(client);
        Assert.Equal("workspace.reset", notification.RootElement.GetProperty("method").GetString());
    }

    [Fact]
    public async Task WebSocket_WhenClientDisconnectsDuringRequest_CancelsInFlightApplicationOperation()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        var application = new FakeExternalIntegrationApplication { BlockFileReads = true };
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath, application);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);
        await SendAsync(client, """{"requestId":"init","method":"initialize","params":{"protocolId":"nullbyte.external","protocolVersion":{"major":1,"minor":0}}}""");
        using var initialize = await ReceiveAsync(client);

        var serverId = Guid.NewGuid();
        await SendAsync(client,
            "{\"requestId\":\"read-blocked\",\"method\":\"files.read\",\"params\":{\"serverId\":\""
            + serverId + "\",\"path\":\"scripts/main.cx\"}}");
        await application.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        client.Abort();

        await application.ReadCancelled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await host.RestartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(IntegrationHostState.Running, host.Status.State);
        var restartedDiscovery = await ReadDiscoveryAsync(discoveryPath);
        Assert.NotEqual(discovery.Token, restartedDiscovery.Token);
    }

    [Fact]
    public async Task WebSocket_WhenOriginIsLoopback_AcceptsConnection()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        client.Options.SetRequestHeader("Origin", "http://localhost:3000");
        await client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken);

        Assert.Equal(WebSocketState.Open, client.State);
    }

    [Fact]
    public async Task RestartAsync_WhenOldCredentialIsReused_RejectsConnection()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);
        var previous = await ReadDiscoveryAsync(discoveryPath);

        await host.RestartAsync(TestContext.Current.CancellationToken);
        var current = await ReadDiscoveryAsync(discoveryPath);
        Assert.NotEqual(previous.Token, current.Token);

        using var staleClient = new ClientWebSocket();
        staleClient.Options.SetRequestHeader("Authorization", $"Bearer {previous.Token}");
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            staleClient.ConnectAsync(new Uri(current.Endpoint), TestContext.Current.CancellationToken));

        using var currentClient = new ClientWebSocket();
        currentClient.Options.SetRequestHeader("Authorization", $"Bearer {current.Token}");
        await currentClient.ConnectAsync(new Uri(current.Endpoint), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WebSocket_WhenOriginHeaderIsPresent_RejectsBrowserOrigin()
    {
        using var directory = new TemporaryDirectory();
        var discoveryPath = directory.GetFilePath("integration.json");
        await using var host = new WebSocketExternalIntegrationHost(discoveryPath);
        await host.StartAsync(TestContext.Current.CancellationToken);

        var discovery = await ReadDiscoveryAsync(discoveryPath);
        using var client = new ClientWebSocket();
        client.Options.SetRequestHeader("Authorization", $"Bearer {discovery.Token}");
        client.Options.SetRequestHeader("Origin", "https://untrusted.example");
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            client.ConnectAsync(new Uri(discovery.Endpoint), TestContext.Current.CancellationToken));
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
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        var buffer = new byte[4096];
        var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
        return JsonDocument.Parse(buffer.AsMemory(0, result.Count));
    }

    private sealed class FakeExternalIntegrationApplication : IExternalIntegrationApplication
    {
        public event Action<GameEvent>? GameEventPublished;
        private Action? sessionChanged;

        public IDisposable SubscribeToEvents(Action<GameEvent> handler, Action? onSessionChanged = null)
        {
            void Forward(GameEvent gameEvent) => handler(gameEvent);
            GameEventPublished += Forward;
            sessionChanged = onSessionChanged;
            return new CallbackDisposable(() =>
            {
                GameEventPublished -= Forward;
                sessionChanged = null;
            });
        }

        public void Publish(GameEvent gameEvent) => GameEventPublished?.Invoke(gameEvent);
        public void PublishSessionChanged() => sessionChanged?.Invoke();

        public Actor? LastActor { get; private set; }
        public Guid LastRunServerId { get; private set; }
        public string? LastRunFileName { get; private set; }
        public IReadOnlyList<string> LastRunArguments { get; private set; } = [];
        public bool BlockFileReads { get; init; }
        public TaskCompletionSource ReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReadCancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ExternalIntegrationServerList> ListServersAsync(
            Actor actor,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ExternalIntegrationServerList(
                [new ExternalIntegrationServer(Guid.NewGuid(), "home", IsCurrent: true)]));

        public Task<ExternalIntegrationWorkspace?> GetWorkspaceAsync(
            Actor actor,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ExternalIntegrationWorkspace?>(
                new ExternalIntegrationWorkspace(Guid.NewGuid(), "home", "/", 8, HasRootAccess: true));

        public Task<CommandResult<DirectoryListingView>> ListDirectoryAsync(
            Actor actor,
            Guid serverId,
            string directory,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CommandResult<DirectoryListingView>.Rejected("not-found", "Not found."));

        public async Task<CommandResult<EditorFileResult>> ReadFileAsync(
            Actor actor,
            Guid serverId,
            string path,
            CancellationToken cancellationToken = default)
        {
            LastActor = actor;
            if (BlockFileReads)
            {
                ReadStarted.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    ReadCancelled.TrySetResult();
                    throw;
                }
            }

            return CommandResult<EditorFileResult>.Success(
                new EditorFileResult(serverId.ToString(), "home", path, "fake content", DateTimeOffset.UnixEpoch));
        }

        public Task<CommandResult<EditorFileResult>> WriteFileAsync(
            Actor actor,
            Guid serverId,
            string path,
            string content,
            DateTimeOffset? expectedModifiedAt,
            bool mustNotExist,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CommandResult<EditorFileResult>.Rejected("read-only", "Writes are disabled in this test."));

        public Task<CommandResult<EditorFileSystemResult>> ManageFileSystemAsync(
            Actor actor,
            Guid serverId,
            EditorFileSystemOperation operation,
            string path,
            string? destinationPath = null,
            bool recursive = false,
            CancellationToken cancellationToken = default)
        {
            LastActor = actor;
            return Task.FromResult(CommandResult<EditorFileSystemResult>.Success(
                new EditorFileSystemResult(serverId.ToString(), "home", path, destinationPath, operation == EditorFileSystemOperation.CreateDirectory)));
        }

        public Task<ScriptCompletionResult> GetCompletionsAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            int caretOffset,
            long documentVersion,
            ScriptCompletionTriggerKind triggerKind,
            char? triggerCharacter,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ScriptCompletionResult(documentId, documentVersion, caretOffset, []));

        public Task<ScriptHoverResult?> GetHoverAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            int caretOffset,
            long documentVersion,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptHoverResult?>(null);

        public Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            int caretOffset,
            long documentVersion,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptSignatureHelp?>(null);

        public Task<ScriptDefinitionResult?> GetDefinitionAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            int caretOffset,
            long documentVersion,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptDefinitionResult?>(null);

        public Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            long documentVersion,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScriptDiagnosticInfo>>(
            [
                new ScriptDiagnosticInfo(
                    "CS0103",
                    "The name 'missing' does not exist in the current context.",
                    ScriptDiagnosticSeverity.Error,
                    1,
                    13,
                    fileName,
                    1,
                    20)
            ]);

        public Task<ScriptStartResult> RunScriptAsync(
            Actor actor,
            Guid serverId,
            string fileName,
            IReadOnlyList<string> arguments,
            CancellationToken cancellationToken = default)
        {
            LastActor = actor;
            LastRunServerId = serverId;
            LastRunFileName = fileName;
            LastRunArguments = arguments.ToArray();
            return Task.FromResult(ScriptStartResult.Success(123, [new ScriptDiagnosticInfo("NB0001", "Test diagnostic", ScriptDiagnosticSeverity.Error, 1, 2)]));
        }


        public Task<ScriptRamCostResult> GetRamCostAsync(
            Actor actor,
            Guid serverId,
            string documentId,
            string fileName,
            string sourceText,
            long documentVersion,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default)
        {
            LastActor = actor;
            return Task.FromResult(new ScriptRamCostResult(
                3.3,
                [new ScriptRamCostComponent("Base script cost", 1.6),
                 new ScriptRamCostComponent("Server.HackAsync()", 1.7)],
                []));
        }
    }

    private sealed class CallbackDisposable(Action dispose) : IDisposable
    {
        private Action? callback = dispose;
        public void Dispose() => Interlocked.Exchange(ref callback, null)?.Invoke();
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
