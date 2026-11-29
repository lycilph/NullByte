using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using NullByte.Editor.Tests.Infrastructure;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.LanguageService;

namespace NullByte.Editor.Tests;

/// <summary>The editor server against a real socket on the loopback interface, with a free port chosen by the OS.</summary>
public sealed class EditorServerTests(EditorServerFixture fixture) : IClassFixture<EditorServerFixture>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private EditorServer Server => fixture.Server;

    private string Token => JsonNode.Parse(File.ReadAllText(fixture.ConnectionFile))!["token"]!.GetValue<string>();

    // ---- start-up ----

    [Fact]
    public void StartAsync_ListensOnTheLoopbackInterface()
    {
        Assert.True(Server.Port > 0);
        Assert.Equal($"ws://127.0.0.1:{Server.Port}/ws", Server.Url);
    }

    [Fact]
    public void StartAsync_WritesTheConnectionFileWithTheUrlTheTokenAndTheProcessId()
    {
        var file = JsonNode.Parse(File.ReadAllText(fixture.ConnectionFile))!;

        Assert.Equal(Server.Url, file["url"]!.GetValue<string>());
        Assert.Equal(64, file["token"]!.GetValue<string>().Length);
        Assert.Equal(Environment.ProcessId, file["pid"]!.GetValue<int>());
    }

    [Fact]
    public async Task StartAsync_WhenThePortIsTakenAndFallbackIsAllowed_ListensOnAnotherPort()
    {
        using var directory = new TemporaryDirectory();
        using var blocker = new TcpListener(IPAddress.Loopback, 0);
        blocker.Start();
        var taken = ((IPEndPoint)blocker.LocalEndpoint).Port;

        await using var server = CreateServer(new EditorServerOptions(Port: taken, FallbackToFreePort: true, ConnectionFilePath: directory.GetPath("editor.json")));

        await server.StartAsync();

        Assert.NotEqual(taken, server.Port);
        Assert.True(server.Port > 0);
    }

    [Fact]
    public async Task StartAsync_WhenThePortIsTakenAndFallbackIsNotAllowed_Throws()
    {
        using var directory = new TemporaryDirectory();
        using var blocker = new TcpListener(IPAddress.Loopback, 0);
        blocker.Start();
        var taken = ((IPEndPoint)blocker.LocalEndpoint).Port;

        await using var server = CreateServer(new EditorServerOptions(Port: taken, ConnectionFilePath: directory.GetPath("editor.json")));

        await Assert.ThrowsAnyAsync<IOException>(() => server.StartAsync());
        Assert.False(File.Exists(directory.GetPath("editor.json")));
    }

    [Fact]
    public async Task DisposeAsync_RemovesTheConnectionFileItWrote()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("editor.json");
        var server = CreateServer(new EditorServerOptions(Port: 0, ConnectionFilePath: path));

        await server.StartAsync();
        Assert.True(File.Exists(path));

        await server.DisposeAsync();

        Assert.False(File.Exists(path));
    }

    // ---- who may connect ----

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("Bearer wrong-token", null, HttpStatusCode.Unauthorized)]
    [InlineData("Basic {token}", null, HttpStatusCode.Unauthorized)]
    [InlineData("Bearer {token}", "http://evil.example", HttpStatusCode.Forbidden)]   // browsers always send Origin
    [InlineData("Bearer {token}", null, HttpStatusCode.BadRequest)]                   // allowed in, but not a WebSocket handshake
    public async Task HttpRequest_WithBadCredentialsOrAnOrigin_IsRefused(string? authorization, string? origin, HttpStatusCode expected)
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, Server.Url.Replace("ws://", "http://", StringComparison.Ordinal));

        if (authorization is not null)
            request.Headers.TryAddWithoutValidation("Authorization", authorization.Replace("{token}", Token, StringComparison.Ordinal));

        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);

        using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Connect_WithAWrongToken_IsRejected()
    {
        await Assert.ThrowsAsync<System.Net.WebSockets.WebSocketException>(() => EditorClient.ConnectAsync(Server.Url, "wrong-token"));
    }

    // ---- requests and answers ----

    [Fact]
    public async Task Request_OverTheWebSocket_IsAnsweredWithTheSameId()
    {
        fixture.UseNewGame();
        await using var client = await ConnectAsync();

        await client.SendAsync(new { id = 5, op = "stat", path = "/home" });
        var response = await client.ReceiveAsync(message => message["id"]?.GetValue<int>() == 5);

        Assert.True(response["ok"]!.GetValue<bool>());
        Assert.Equal("directory", response["result"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task GetStatus_ListsTheConnectedEditorsAndForgetsThemWhenTheyLeave()
    {
        await WaitUntilAsync(() => Server.GetStatus().Connections.Count == 0);

        var client = await ConnectAsync();

        var connection = Assert.Single(Server.GetStatus().Connections);
        Assert.True(DateTimeOffset.UtcNow - connection.ConnectedAt < TimeSpan.FromMinutes(1));

        await client.DisposeAsync();

        await WaitUntilAsync(() => Server.GetStatus().Connections.Count == 0);
    }

    // ---- what the server tells the editors on its own ----

    [Fact]
    public async Task OnGameChanged_TellsTheEditorsToReset()
    {
        await using var client = await ConnectAsync();

        fixture.UseNewGame();

        await client.ReceiveEventAsync("reset");
    }

    [Fact]
    public async Task FileChange_OnADiscoveredServer_IsBroadcast_AndOnAHiddenServerIsNot()
    {
        await using var client = await ConnectAsync();
        var game = fixture.UseNewGame();
        await client.ReceiveEventAsync("reset");

        game.Files.WriteFile("n00dles", "hidden.cx", "x");   // n00dles is not discovered yet
        game.Files.WriteFile("home", "shown.cx", "x");

        var change = await client.ReceiveEventAsync("fileChanged");

        Assert.Equal("/home/shown.cx", change["path"]!.GetValue<string>());
        Assert.False(change["isDirectory"]!.GetValue<bool>());
    }

    [Fact]
    public async Task DiscoveringAServer_IsBroadcastAsACreatedEntryAtTheRoot()
    {
        await using var client = await ConnectAsync();
        var game = fixture.UseNewGame();
        await client.ReceiveEventAsync("reset");

        game.NetworkService.Scan("home");

        var change = await client.ReceiveEventAsync("fileChanged");

        Assert.Equal("created", change["type"]!.GetValue<string>());
        Assert.Equal("/n00dles", change["path"]!.GetValue<string>());
    }

    // ---- helpers ----

    /// <summary>Connects once the previous test's connection is gone, and returns once the server has registered this one.</summary>
    private async Task<EditorClient> ConnectAsync()
    {
        await WaitUntilAsync(() => Server.GetStatus().Connections.Count == 0);

        var client = await EditorClient.ConnectAsync(Server.Url, Token);

        await WaitUntilAsync(() => Server.GetStatus().Connections.Count == 1);

        return client;
    }

    private static EditorServer CreateServer(EditorServerOptions options)
        => new(() => null, new ScriptCompiler(), new ScriptLanguageService(), options);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;

        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition was not met in time.");

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}

/// <summary>One running editor server for all the tests in <see cref="EditorServerTests"/>, which run one at a time.</summary>
public sealed class EditorServerFixture : IAsyncLifetime
{
    private readonly TemporaryDirectory directory = new();
    private EditorHarness? game;

    public EditorServer Server { get; private set; } = null!;

    public string ConnectionFile => directory.GetPath("editor.json");

    public async ValueTask InitializeAsync()
    {
        Server = new EditorServer(
            () => game?.Backend,
            new ScriptCompiler(),
            new ScriptLanguageService(),
            new EditorServerOptions(Port: 0, ConnectionFilePath: ConnectionFile));

        await Server.StartAsync();
    }

    /// <summary>Replaces the running game, the way loading a save does, and tells the server about it.</summary>
    internal EditorHarness UseNewGame()
    {
        game = EditorTestSetup.CreateHarness();
        Server.OnGameChanged();

        return game;
    }

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();

        directory.Dispose();
    }
}
