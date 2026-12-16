using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NullByte.Core.Integrations;

namespace NullByte.Infrastructure.Integrations;

/// <summary>
/// Hosts the first version of the local external-integration transport. The listener is bound
/// exclusively to IPv4 loopback and is independently started/stopped during a game session.
/// </summary>
public sealed class WebSocketExternalIntegrationHost : IExternalIntegrationHost
{
    private const string ProtocolId = "nullbyte.external";
    private const int ProtocolMajor = 1;
    private const int ProtocolMinor = 0;
    private const int MaximumMessageBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim lifecycleLock = new(1, 1);
    private readonly string discoveryPath;
    private IntegrationHostStatus status = IntegrationHostStatus.Stopped;
    private HttpListener? listener;
    private CancellationTokenSource? lifetime;
    private Task? acceptLoop;
    private WebSocket? activeSocket;
    private string? instanceId;
    private string? credential;
    private int disposed;

    public WebSocketExternalIntegrationHost()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "integration.json"))
    {
    }

    /// <summary>Allows tests to isolate discovery data in a temporary directory.</summary>
    public WebSocketExternalIntegrationHost(string discoveryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(discoveryPath);
        this.discoveryPath = Path.GetFullPath(discoveryPath);
    }

    public IntegrationHostStatus Status => Volatile.Read(ref status);

    public event EventHandler? StatusChanged;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        await lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Status.State == IntegrationHostState.Running)
                return;

            await StartCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lifecycleLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lifecycleLock.Release();
        }
    }

    public async Task RestartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        await lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopCoreAsync(cancellationToken).ConfigureAwait(false);
            await StartCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lifecycleLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        await StopAsync().ConfigureAwait(false);
        lifecycleLock.Dispose();
    }

    private async Task StartCoreAsync(CancellationToken cancellationToken)
    {
        SetStatus(new IntegrationHostStatus(IntegrationHostState.Starting));
        HttpListener? newListener = null;
        CancellationTokenSource? newLifetime = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var port = GetAvailableLoopbackPort();
            var endpoint = new Uri($"ws://127.0.0.1:{port}/");
            var newInstanceId = Guid.NewGuid().ToString("N");
            var newCredential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

            newListener = new HttpListener();
            newListener.Prefixes.Add($"http://127.0.0.1:{port}/");
            newListener.Start();

            await WriteDiscoveryAsync(endpoint, newInstanceId, newCredential, cancellationToken)
                .ConfigureAwait(false);

            newLifetime = new CancellationTokenSource();
            listener = newListener;
            lifetime = newLifetime;
            instanceId = newInstanceId;
            credential = newCredential;
            acceptLoop = AcceptLoopAsync(newListener, newLifetime.Token);
            SetStatus(new IntegrationHostStatus(IntegrationHostState.Running, endpoint));
        }
        catch (Exception exception)
        {
            newLifetime?.Cancel();
            newLifetime?.Dispose();
            newListener?.Close();
            await DeleteDiscoveryIfOwnedAsync(instanceId).ConfigureAwait(false);
            listener = null;
            lifetime = null;
            acceptLoop = null;
            instanceId = null;
            credential = null;
            SetStatus(new IntegrationHostStatus(IntegrationHostState.Faulted, FailureMessage: exception.Message));
            throw;
        }
    }

    private async Task StopCoreAsync(CancellationToken cancellationToken)
    {
        if (Status.State == IntegrationHostState.Stopped)
            return;

        SetStatus(new IntegrationHostStatus(IntegrationHostState.Stopping, Status.Endpoint));
        var stoppingInstanceId = instanceId;
        var stoppingLifetime = lifetime;
        var stoppingListener = listener;
        var stoppingAcceptLoop = acceptLoop;
        var socket = activeSocket;

        stoppingLifetime?.Cancel();
        try
        {
            socket?.Abort();
        }
        catch (ObjectDisposedException)
        {
            // The connection completed concurrently with shutdown.
        }

        stoppingListener?.Close();

        if (stoppingAcceptLoop is not null)
        {
            try
            {
                await stoppingAcceptLoop.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpListenerException)
            {
                // Closing the listener is the expected way to interrupt GetContextAsync.
            }
            catch (ObjectDisposedException)
            {
                // Listener was already closed.
            }
            catch (OperationCanceledException) when (stoppingLifetime?.IsCancellationRequested == true)
            {
                // Expected during shutdown.
            }
        }

        await DeleteDiscoveryIfOwnedAsync(stoppingInstanceId).ConfigureAwait(false);
        stoppingLifetime?.Dispose();
        listener = null;
        lifetime = null;
        acceptLoop = null;
        activeSocket = null;
        instanceId = null;
        credential = null;
        SetStatus(IntegrationHostStatus.Stopped);
    }

    private async Task AcceptLoopAsync(HttpListener httpListener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await httpListener.GetContextAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (HttpListenerException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            _ = HandleConnectionAsync(context, cancellationToken);
        }
    }

    private async Task HandleConnectionAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        if (!context.Request.IsWebSocketRequest)
        {
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.Close();
            return;
        }

        var remoteAddress = context.Request.RemoteEndPoint?.Address;
        if (remoteAddress is null || !IPAddress.IsLoopback(remoteAddress))
        {
            context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
            context.Response.Close();
            return;
        }

        if (!IsAuthorized(context.Request.Headers[HttpRequestHeader.Authorization]))
        {
            context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
            context.Response.Close();
            return;
        }

        var acceptedSocket = await TryReserveClientAsync(context, cancellationToken).ConfigureAwait(false);
        if (acceptedSocket is null)
            return;

        try
        {
            await using var socketLifetime = new AsyncSocketLifetime(acceptedSocket);
            await ProcessClientAsync(acceptedSocket, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Integration stop closes the session; it does not affect game-owned processes.
        }
        catch (WebSocketException)
        {
            // A client disconnect is an ordinary session end.
        }
        finally
        {
            Interlocked.CompareExchange(ref activeSocket, null, acceptedSocket);
        }
    }

    private async Task<WebSocket?> TryReserveClientAsync(
        HttpListenerContext context,
        CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref activeSocket, BusySocket.Instance, null) is not null)
        {
            context.Response.StatusCode = (int)HttpStatusCode.Conflict;
            context.Response.Close();
            return null;
        }

        try
        {
            var accepted = await context.AcceptWebSocketAsync(subProtocol: null).ConfigureAwait(false);
            Interlocked.Exchange(ref activeSocket, accepted.WebSocket);
            return accepted.WebSocket;
        }
        catch
        {
            Interlocked.CompareExchange(ref activeSocket, null, BusySocket.Instance);
            throw;
        }
    }

    private async Task ProcessClientAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult received;
            do
            {
                received = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (received.MessageType == WebSocketMessageType.Close)
                    return;

                if (received.MessageType != WebSocketMessageType.Text)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.InvalidMessageType, "Text messages are required.", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                if (message.Length + received.Count > MaximumMessageBytes)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message limit exceeded.", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                message.Write(buffer, 0, received.Count);
            }
            while (!received.EndOfMessage);

            await ProcessMessageAsync(socket, message.ToArray(), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ProcessMessageAsync(WebSocket socket, byte[] payload, CancellationToken cancellationToken)
    {
        JsonElement requestId = default;
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new JsonException("A request must be a JSON object.");

            if (root.TryGetProperty("requestId", out var id))
                requestId = id.Clone();

            if (!root.TryGetProperty("method", out var methodElement) ||
                methodElement.ValueKind != JsonValueKind.String)
            {
                await SendErrorAsync(socket, requestId, "invalid-request", "The request method is required.", cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            var method = methodElement.GetString();
            if (method == "initialize")
            {
                await SendResultAsync(socket, requestId, new
                {
                    protocolId = ProtocolId,
                    protocolVersion = new { major = ProtocolMajor, minor = ProtocolMinor },
                    gameInstanceId = instanceId
                }, cancellationToken).ConfigureAwait(false);
            }
            else if (method == "ping")
            {
                await SendResultAsync(socket, requestId, new { status = "ok" }, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                await SendErrorAsync(socket, requestId, "method-not-found", $"Unknown method '{method}'.", cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (JsonException)
        {
            await SendErrorAsync(socket, requestId, "invalid-json", "The request contains invalid JSON.", cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static Task SendResultAsync(
        WebSocket socket,
        JsonElement requestId,
        object result,
        CancellationToken cancellationToken) =>
        SendEnvelopeAsync(socket, new { requestId, result }, cancellationToken);

    private static Task SendErrorAsync(
        WebSocket socket,
        JsonElement requestId,
        string code,
        string message,
        CancellationToken cancellationToken) =>
        SendEnvelopeAsync(socket, new { requestId, error = new { code, message } }, cancellationToken);

    private static async Task SendEnvelopeAsync(WebSocket socket, object envelope, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
        await socket.SendAsync(json, WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
            .ConfigureAwait(false);
    }

    private bool IsAuthorized(string? authorizationHeader)
    {
        if (credential is null ||
            authorizationHeader is null ||
            !authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var supplied = Encoding.UTF8.GetBytes(authorizationHeader["Bearer ".Length..]);
        var expected = Encoding.UTF8.GetBytes(credential);
        return supplied.Length == expected.Length && CryptographicOperations.FixedTimeEquals(supplied, expected);
    }

    private async Task WriteDiscoveryAsync(
        Uri endpoint,
        string newInstanceId,
        string newCredential,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(discoveryPath)
            ?? throw new InvalidOperationException("The discovery path must have a parent directory.");
        Directory.CreateDirectory(directory);

        var processStartTime = System.Diagnostics.Process.GetCurrentProcess().StartTime
            .ToUniversalTime()
            .ToString("O");
        var document = new DiscoveryDocument(
            ProtocolId,
            ProtocolMajor,
            ProtocolMinor,
            endpoint.ToString(),
            newCredential,
            newInstanceId,
            Environment.ProcessId,
            processStartTime);
        var json = JsonSerializer.Serialize(document, JsonOptions);
        var temporaryPath = $"{discoveryPath}.{Guid.NewGuid():N}.tmp";

        await File.WriteAllTextAsync(temporaryPath, json, cancellationToken).ConfigureAwait(false);
        try
        {
            File.Move(temporaryPath, discoveryPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private async Task DeleteDiscoveryIfOwnedAsync(string? expectedInstanceId)
    {
        if (expectedInstanceId is null || !File.Exists(discoveryPath))
            return;

        try
        {
            await using var stream = File.OpenRead(discoveryPath);
            var document = await JsonSerializer.DeserializeAsync<DiscoveryDocument>(stream, JsonOptions)
                .ConfigureAwait(false);
            if (document?.InstanceId == expectedInstanceId)
                File.Delete(discoveryPath);
        }
        catch (IOException)
        {
            // Best-effort cleanup; a later start replaces stale discovery data atomically.
        }
        catch (JsonException)
        {
            // Do not remove a file whose ownership cannot be established.
        }
    }

    private static int GetAvailableLoopbackPort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    private void SetStatus(IntegrationHostStatus next)
    {
        Volatile.Write(ref status, next);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record DiscoveryDocument(
        string ProtocolId,
        int ProtocolMajor,
        int ProtocolMinor,
        string Endpoint,
        string Token,
        string InstanceId,
        int ProcessId,
        string ProcessStartTime);

    private sealed class AsyncSocketLifetime(WebSocket socket) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            socket.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class BusySocket : WebSocket
    {
        public static BusySocket Instance { get; } = new();

        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => WebSocketState.Connecting;
        public override string? SubProtocol => null;
        public override void Abort() { }
        public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
        public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
        public override void Dispose() { }
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) => throw new NotSupportedException();
        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
