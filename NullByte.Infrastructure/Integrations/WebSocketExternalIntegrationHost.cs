using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.Integrations;

namespace NullByte.Infrastructure.Integrations;

/// <summary>
/// Hosts the local external-integration WebSocket transport. The TCP listener binds directly
/// to loopback, avoiding HTTP URL reservations and allowing ordinary users to start it at runtime.
/// </summary>
public sealed class WebSocketExternalIntegrationHost : IExternalIntegrationHost
{
    private const string ProtocolId = "nullbyte.external";
    private const int ProtocolMajor = 1;
    private const int ProtocolMinor = 3;
    private const int MaximumMessageBytes = 1024 * 1024;
    private const int MaximumHandshakeBytes = 16 * 1024;
    private const int MaximumConcurrentConnections = 8;
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
    private const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim connectionSlots = new(MaximumConcurrentConnections, MaximumConcurrentConnections);
    private readonly object connectionTasksLock = new();
    private readonly HashSet<Task> connectionTasks = [];
    private readonly string discoveryPath;
    private readonly ExternalIntegrationProtocolHandler? protocolHandler;
    private FileStream? discoveryLock;
    private IntegrationHostStatus status = IntegrationHostStatus.Stopped;
    private TcpListener? listener;
    private TcpClient? activeClient;
    private WebSocket? activeSocket;
    private TaskCompletionSource? activeSessionCompletion;
    private CancellationTokenSource? lifetime;
    private Task? acceptLoop;
    private string? instanceId;
    private string? credential;
    private int hasActiveClient;
    private int disposed;

    public WebSocketExternalIntegrationHost(IExternalIntegrationApplication application)
        : this(GetDefaultDiscoveryPath(), application)
    {
    }

    /// <summary>Allows tests to isolate discovery data in a temporary directory.</summary>
    public WebSocketExternalIntegrationHost(string discoveryPath)
        : this(discoveryPath, application: null)
    {
    }

    public WebSocketExternalIntegrationHost(string discoveryPath, IExternalIntegrationApplication? application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(discoveryPath);
        this.discoveryPath = Path.GetFullPath(discoveryPath);
        protocolHandler = application is null ? null : new ExternalIntegrationProtocolHandler(application);
    }

    private static string GetDefaultDiscoveryPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NullByte", "integration.json");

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
            await StopCoreAsync(CancellationToken.None).ConfigureAwait(false);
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
            await StopCoreAsync(CancellationToken.None).ConfigureAwait(false);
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
        TcpListener? newListener = null;
        CancellationTokenSource? newLifetime = null;
        FileStream? newDiscoveryLock = null;
        var newInstanceId = Guid.NewGuid().ToString("N");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var discoveryDirectory = Path.GetDirectoryName(discoveryPath)
                ?? throw new InvalidOperationException("The discovery path must have a parent directory.");
            Directory.CreateDirectory(discoveryDirectory);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(discoveryDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            newDiscoveryLock = new FileStream(
                $"{discoveryPath}.lock",
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode($"{discoveryPath}.lock", UnixFileMode.UserRead | UnixFileMode.UserWrite);

            newListener = new TcpListener(IPAddress.Loopback, 0);
            newListener.Start();
            var port = ((IPEndPoint)newListener.LocalEndpoint).Port;
            var endpoint = new Uri($"ws://127.0.0.1:{port}/");
            var newCredential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

            await WriteDiscoveryAsync(endpoint, newInstanceId, newCredential, cancellationToken)
                .ConfigureAwait(false);

            newLifetime = new CancellationTokenSource();
            discoveryLock = newDiscoveryLock;
            newDiscoveryLock = null;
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
            newDiscoveryLock?.Dispose();
            discoveryLock?.Dispose();
            discoveryLock = null;
            newListener?.Stop();
            await DeleteDiscoveryIfOwnedAsync(newInstanceId).ConfigureAwait(false);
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
        var stoppingDiscoveryLock = discoveryLock;
        var stoppingLifetime = lifetime;
        var stoppingListener = listener;
        var stoppingAcceptLoop = acceptLoop;
        var socket = activeSocket;
        var client = activeClient;
        var sessionCompletion = activeSessionCompletion;

        stoppingLifetime?.Cancel();
        try
        {
            socket?.Abort();
            client?.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // The connection completed concurrently with shutdown.
        }

        stoppingListener?.Stop();

        if (stoppingAcceptLoop is not null)
        {
            try
            {
                await stoppingAcceptLoop.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException) when (stoppingLifetime?.IsCancellationRequested == true)
            {
                // Stopping the listener interrupts AcceptTcpClientAsync.
            }
            catch (ObjectDisposedException) when (stoppingLifetime?.IsCancellationRequested == true)
            {
                // Listener was already stopped.
            }
            catch (OperationCanceledException) when (stoppingLifetime?.IsCancellationRequested == true)
            {
                // Expected during shutdown.
            }
        }

        if (sessionCompletion is not null)
            await sessionCompletion.Task.ConfigureAwait(false);

        Task[] pendingConnections;
        lock (connectionTasksLock)
            pendingConnections = connectionTasks.ToArray();
        if (pendingConnections.Length > 0)
            await Task.WhenAll(pendingConnections).ConfigureAwait(false);

        await DeleteDiscoveryIfOwnedAsync(stoppingInstanceId).ConfigureAwait(false);
        stoppingDiscoveryLock?.Dispose();
        discoveryLock = null;
        stoppingLifetime?.Dispose();
        listener = null;
        activeClient = null;
        activeSocket = null;
        lifetime = null;
        acceptLoop = null;
        instanceId = null;
        credential = null;
        SetStatus(IntegrationHostStatus.Stopped);
    }

    private async Task AcceptLoopAsync(TcpListener tcpListener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await tcpListener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (!connectionSlots.Wait(0))
            {
                try
                {
                    await WriteHttpResponseAsync(client, 503, "Service Unavailable", cancellationToken).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // The client may close while the busy response is being written.
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // Host shutdown may interrupt the busy response.
                }
                finally
                {
                    client.Dispose();
                }

                continue;
            }

            var connectionTask = HandleConnectionSafelyAsync(client, cancellationToken);
            lock (connectionTasksLock)
                connectionTasks.Add(connectionTask);
            _ = RemoveCompletedConnectionAsync(connectionTask);
        }
    }

    private async Task RemoveCompletedConnectionAsync(Task connectionTask)
    {
        try
        {
            await connectionTask.ConfigureAwait(false);
        }
        finally
        {
            lock (connectionTasksLock)
                connectionTasks.Remove(connectionTask);
        }
    }

    private async Task HandleConnectionSafelyAsync(TcpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await HandleConnectionAsync(client, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host shutdown cancels pending handshakes and active sessions.
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("External integration connection failed: {0}", exception);
            client.Dispose();
        }
        finally
        {
            connectionSlots.Release();
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            var remoteAddress = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (remoteAddress is null || !IPAddress.IsLoopback(remoteAddress))
            {
                await WriteHttpResponseAsync(client, 403, "Forbidden", cancellationToken).ConfigureAwait(false);
                return;
            }

            var stream = client.GetStream();
            string requestText;
            using var handshakeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            handshakeTimeout.CancelAfter(HandshakeTimeout);
            try
            {
                requestText = await ReadHandshakeAsync(stream, handshakeTimeout.Token).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                // A slow or abandoned handshake must not occupy a connection slot indefinitely.
                return;
            }

            var request = ParseHandshake(requestText);
            if (request is not null &&
                request.Headers.TryGetValue("Origin", out var origin) &&
                !IsLoopbackOrigin(origin))
            {
                await WriteHttpResponseAsync(client, 403, "Forbidden", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (request is null || request.Path != "/" ||
                !request.Headers.TryGetValue("Upgrade", out var upgrade) ||
                !string.Equals(upgrade, "websocket", StringComparison.OrdinalIgnoreCase) ||
                !request.Headers.TryGetValue("Connection", out var connection) ||
                !connection.Split(',').Any(value => string.Equals(value.Trim(), "upgrade", StringComparison.OrdinalIgnoreCase)) ||
                !request.Headers.TryGetValue("Sec-WebSocket-Version", out var version) ||
                version != "13" ||
                !request.Headers.TryGetValue("Sec-WebSocket-Key", out var webSocketKey))
            {
                await WriteHttpResponseAsync(client, 400, "Bad Request", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!request.Headers.TryGetValue("Authorization", out var authorization) || !IsAuthorized(authorization))
            {
                await WriteHttpResponseAsync(client, 401, "Unauthorized", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (Interlocked.CompareExchange(ref hasActiveClient, 1, 0) != 0)
            {
                await WriteHttpResponseAsync(client, 409, "Conflict", cancellationToken).ConfigureAwait(false);
                return;
            }

            var sessionCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            activeSessionCompletion = sessionCompletion;
            try
            {
                var accept = Convert.ToBase64String(
                    SHA1.HashData(Encoding.ASCII.GetBytes(webSocketKey + WebSocketGuid)));
                var response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 101 Switching Protocols\r\n" +
                    "Upgrade: websocket\r\n" +
                    "Connection: Upgrade\r\n" +
                    $"Sec-WebSocket-Accept: {accept}\r\n\r\n");
                await stream.WriteAsync(response, cancellationToken).ConfigureAwait(false);
                activeClient = client;
                var socket = WebSocket.CreateFromStream(
                    stream,
                    isServer: true,
                    subProtocol: null,
                    keepAliveInterval: TimeSpan.FromSeconds(30));
                activeSocket = socket;
                try
                {
                    var actor = new Actor(ActorKind.Integration, $"session-{Guid.NewGuid():N}");
                    await ProcessClientAsync(socket, actor, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    Interlocked.CompareExchange(ref activeSocket, null, socket);
                    Interlocked.CompareExchange(ref activeClient, null, client);
                    socket.Dispose();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Integration stop closes the session; it does not affect game-owned processes.
            }
            catch (WebSocketException)
            {
                // A client disconnect is an ordinary session end.
            }
            catch (IOException)
            {
                // The client may close while the handshake response is being written.
            }
            finally
            {
                Volatile.Write(ref hasActiveClient, 0);
                Interlocked.CompareExchange(ref activeSessionCompletion, null, sessionCompletion);
                sessionCompletion.TrySetResult();
            }
        }
    }

    private static async Task<string> ReadHandshakeAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var oneByte = new byte[1];
        while (buffer.Length < MaximumHandshakeBytes)
        {
            var read = await stream.ReadAsync(oneByte, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                throw new IOException("Client closed before completing the WebSocket handshake.");

            buffer.WriteByte(oneByte[0]);
            var length = buffer.Length;
            if (length >= 4)
            {
                var bytes = buffer.GetBuffer();
                if (bytes[length - 4] == 13 && bytes[length - 3] == 10 &&
                    bytes[length - 2] == 13 && bytes[length - 1] == 10)
                {
                    return Encoding.ASCII.GetString(bytes, 0, checked((int)length));
                }
            }
        }

        throw new IOException("WebSocket handshake headers exceeded the configured limit.");
    }

    private static bool IsLoopbackOrigin(string origin)
    {
        return Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            uri.IsLoopback;
    }

    private static HandshakeRequest? ParseHandshake(string requestText)
    {
        var lines = requestText.Split("\r\n", StringSplitOptions.None);
        if (lines.Length < 2)
            return null;

        var requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length != 3 || requestLine[0] != "GET" || requestLine[2] != "HTTP/1.1")
            return null;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            if (line.Length == 0)
                break;
            var separator = line.IndexOf(':');
            if (separator <= 0)
                return null;
            headers[line[..separator].Trim()] = line[(separator + 1)..].Trim();
        }

        return new HandshakeRequest(requestLine[1], headers);
    }

    private static Task WriteHttpResponseAsync(
        TcpClient client,
        int statusCode,
        string reason,
        CancellationToken cancellationToken)
    {
        var response = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {statusCode} {reason}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
        return client.GetStream().WriteAsync(response, cancellationToken).AsTask();
    }

    private async Task ProcessClientAsync(WebSocket socket, Actor actor, CancellationToken hostCancellationToken)
    {
        const int maximumConcurrentRequests = 32;
        using var sessionLifetime = CancellationTokenSource.CreateLinkedTokenSource(hostCancellationToken);
        var sessionToken = sessionLifetime.Token;
        var buffer = new byte[8192];
        var initialized = false;
        var sendLock = new SemaphoreSlim(1, 1);
        var pendingRequests = new List<Task>();
        IDisposable? eventSubscription = null;
        try
        {
            while (socket.State == WebSocketState.Open && !sessionToken.IsCancellationRequested)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult received;
                do
                {
                    received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), sessionToken).ConfigureAwait(false);
                    if (received.MessageType == WebSocketMessageType.Close)
                        return;
                    if (received.MessageType != WebSocketMessageType.Text)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.InvalidMessageType, "Text messages are required.", sessionToken).ConfigureAwait(false);
                        return;
                    }
                    if (message.Length + received.Count > MaximumMessageBytes)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message limit exceeded.", sessionToken).ConfigureAwait(false);
                        return;
                    }
                    message.Write(buffer, 0, received.Count);
                } while (!received.EndOfMessage);

                var payload = message.ToArray();
                var requestedMinor = ReadRequestedProtocolMinor(payload);
                Action onInitialized = () =>
                {
                    if (requestedMinor >= 1 && protocolHandler is not null && eventSubscription is null)
                    {
                        eventSubscription = protocolHandler.SubscribeToEvents(
                            gameEvent =>
                            {
                                if (gameEvent is FileChangedEvent changed)
                                    _ = SendFileChangedNotificationAsync(socket, sendLock, changed, sessionToken);
                            },
                            () => _ = SendWorkspaceResetNotificationAsync(socket, sendLock, sessionToken));
                    }
                };

                // Initialization changes session state and must finish before ordinary requests
                // are dispatched. Once initialized, requests run independently of the receive
                // loop so a peer disconnect can be observed while application work is pending.
                if (!initialized || IsInitializeRequest(payload))
                {
                    initialized = await ProcessMessageAsync(
                        socket, actor, payload, initialized, sendLock, sessionToken, onInitialized)
                        .ConfigureAwait(false);
                    continue;
                }

                pendingRequests.RemoveAll(task => task.IsCompleted);
                if (pendingRequests.Count >= maximumConcurrentRequests)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.PolicyViolation,
                        "Too many concurrent requests.",
                        sessionToken).ConfigureAwait(false);
                    return;
                }

                pendingRequests.Add(ObserveRequestAsync(
                    socket, actor, payload, initialized, sendLock, sessionToken));
            }
        }
        finally
        {
            // Cancelling this token stops in-flight application operations when the peer
            // disconnects, sends a close frame, or the host shuts down. Launched game scripts
            // remain owned by the game process and are deliberately not terminated here.
            sessionLifetime.Cancel();
            eventSubscription?.Dispose();
            if (pendingRequests.Count > 0)
                await Task.WhenAll(pendingRequests).ConfigureAwait(false);
            sendLock.Dispose();
        }
    }

    private async Task ObserveRequestAsync(
        WebSocket socket,
        Actor actor,
        byte[] payload,
        bool initialized,
        SemaphoreSlim sendLock,
        CancellationToken sessionToken)
    {
        try
        {
            await ProcessMessageAsync(
                socket, actor, payload, initialized, sendLock, sessionToken, onInitialized: static () => { })
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (sessionToken.IsCancellationRequested)
        {
            // A disconnected client no longer owns the in-flight request.
        }
        catch (WebSocketException)
        {
            // The peer may disappear while an operation response is being sent.
        }
        catch (IOException)
        {
            // The underlying socket may close before the response is written.
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("External integration request failed: {0}", exception);
        }
    }

    private static bool IsInitializeRequest(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("method", out var method) &&
                method.ValueKind == JsonValueKind.String &&
                string.Equals(method.GetString(), "initialize", StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<bool> ProcessMessageAsync(
        WebSocket socket,
        Actor actor,
        byte[] payload,
        bool initialized,
        SemaphoreSlim sendLock,
        CancellationToken cancellationToken,
        Action onInitialized)
    {
        object? requestId = null;
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new JsonException("A request must be a JSON object.");
            if (!root.TryGetProperty("requestId", out var id))
                return initialized;
            requestId = id.Clone();
            if (!root.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
            {
                await SendErrorAsync(socket, requestId, "invalid-request", "The request method is required.", sendLock, cancellationToken).ConfigureAwait(false);
                return initialized;
            }
            var method = methodElement.GetString()!;
            var parameters = root.TryGetProperty("params", out var suppliedParameters) ? suppliedParameters : default;
            if (method == "initialize")
            {
                if (!TryReadProtocolVersion(parameters, out var protocolId, out var major, out var minor))
                {
                    await SendErrorAsync(socket, requestId, "invalid-params", "Initialize requires protocolId and protocolVersion.major/minor.", sendLock, cancellationToken).ConfigureAwait(false);
                    return false;
                }
                if (!string.Equals(protocolId, ProtocolId, StringComparison.Ordinal))
                {
                    await SendErrorAsync(socket, requestId, "protocol-mismatch", $"Expected protocol '{ProtocolId}'.", sendLock, cancellationToken).ConfigureAwait(false);
                    return false;
                }
                if (major != ProtocolMajor)
                {
                    await SendErrorAsync(socket, requestId, "protocol-version-unsupported", $"Protocol major version {major} is not supported.", sendLock, cancellationToken).ConfigureAwait(false);
                    return false;
                }
                var negotiatedMinor = Math.Min(minor, ProtocolMinor);
                ExternalIntegrationInitialization initialization = protocolHandler is null
                    ? new ExternalIntegrationInitialization(false, Array.Empty<string>())
                    : await protocolHandler.GetInitializationInfoAsync(
                        actor, cancellationToken, negotiatedMinor).ConfigureAwait(false);
                // Keep the send lock while installing the event subscription. Notifications
                // can then be queued immediately, but cannot overtake the initialize response.
                await sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (!initialized)
                        onInitialized();

                    var response = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        requestId,
                        result = new
                        {
                            protocolId = ProtocolId,
                            protocolVersion = new { major = ProtocolMajor, minor = negotiatedMinor },
                            gameInstanceId = instanceId,
                            gameReady = initialization.GameReady,
                            capabilities = initialization.Capabilities
                        }
                    }, JsonOptions);
                    await socket.SendAsync(
                        new ArraySegment<byte>(response),
                        WebSocketMessageType.Text,
                        true,
                        cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    sendLock.Release();
                }
                return true;
            }
            if (!initialized)
            {
                await SendErrorAsync(socket, requestId, "not-initialized", "Initialize protocol compatibility before sending requests.", sendLock, cancellationToken).ConfigureAwait(false);
                return false;
            }
            if (method == "ping")
            {
                await SendResultAsync(socket, requestId, new { status = "ok" }, sendLock, cancellationToken).ConfigureAwait(false);
                return true;
            }
            if (protocolHandler is null)
            {
                await SendErrorAsync(socket, requestId, "integration-unavailable", "The external integration application services are not configured.", sendLock, cancellationToken).ConfigureAwait(false);
                return true;
            }
            var result = await protocolHandler.HandleAsync(method, parameters, actor, cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
                await SendResultAsync(socket, requestId, result.Value, sendLock, cancellationToken).ConfigureAwait(false);
            else
                await SendErrorAsync(socket, requestId, result.ErrorCode ?? "operation-failed", result.ErrorMessage ?? "The integration request failed.", sendLock, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (JsonException)
        {
            await SendErrorAsync(socket, requestId, "invalid-json", "The request contains invalid JSON.", sendLock, cancellationToken).ConfigureAwait(false);
            return initialized;
        }
    }

    private static int ReadRequestedProtocolMinor(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("method", out var method) && method.ValueKind == JsonValueKind.String &&
                method.GetString() == "initialize" &&
                root.TryGetProperty("params", out var parameters) && parameters.ValueKind == JsonValueKind.Object &&
                parameters.TryGetProperty("protocolVersion", out var version) && version.ValueKind == JsonValueKind.Object &&
                version.TryGetProperty("minor", out var minor) && minor.TryGetInt32(out var value))
            {
                return value;
            }
        }
        catch (JsonException)
        {
            // The normal request handler reports malformed JSON to the client.
        }

        return 0;
    }

    private static bool TryReadProtocolVersion(JsonElement parameters, out string? protocolId, out int major, out int minor)
    {
        protocolId = null;
        major = 0;
        minor = 0;
        if (parameters.ValueKind != JsonValueKind.Object ||
            !parameters.TryGetProperty("protocolId", out var protocolElement) || protocolElement.ValueKind != JsonValueKind.String ||
            !parameters.TryGetProperty("protocolVersion", out var versionElement) || versionElement.ValueKind != JsonValueKind.Object ||
            !versionElement.TryGetProperty("major", out var majorElement) || !majorElement.TryGetInt32(out major) ||
            !versionElement.TryGetProperty("minor", out var minorElement) || !minorElement.TryGetInt32(out minor) ||
            major < 1 || minor < 0)
            return false;
        protocolId = protocolElement.GetString();
        return !string.IsNullOrWhiteSpace(protocolId);
    }

    private static Task SendResultAsync(
        WebSocket socket, object? requestId, object? result, SemaphoreSlim sendLock, CancellationToken cancellationToken) =>
        SendEnvelopeAsync(socket, new { requestId, result }, sendLock, cancellationToken);

    private static Task SendErrorAsync(
        WebSocket socket, object? requestId, string code, string message, SemaphoreSlim sendLock, CancellationToken cancellationToken) =>
        SendEnvelopeAsync(socket, new { requestId, error = new { code, message } }, sendLock, cancellationToken);

    private static async Task SendWorkspaceResetNotificationAsync(
        WebSocket socket, SemaphoreSlim sendLock, CancellationToken cancellationToken)
    {
        try
        {
            await SendNotificationAsync(
                socket, sendLock, new { method = "workspace.reset" }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Could not send an external integration workspace-reset notification: {0}", exception);
        }
    }

    private static Task SendNotificationAsync(
        WebSocket socket, SemaphoreSlim sendLock, object notification, CancellationToken cancellationToken) =>
        SendEnvelopeAsync(socket, notification, sendLock, cancellationToken);

    private static async Task SendFileChangedNotificationAsync(
        WebSocket socket,
        SemaphoreSlim sendLock,
        FileChangedEvent changed,
        CancellationToken cancellationToken)
    {
        try
        {
            await SendEnvelopeAsync(socket, new
            {
                method = "files.changed",
                @params = new
                {
                    sequence = changed.Sequence,
                    serverId = changed.ServerId,
                    hostname = changed.Hostname,
                    path = changed.Path,
                    kind = changed.Kind,
                    isDirectory = changed.IsDirectory
                }
            }, sendLock, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Could not send an external integration file-change notification: {0}", exception);
        }
    }

    private static async Task SendEnvelopeAsync(
        WebSocket socket, object envelope, SemaphoreSlim sendLock, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
        await sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await socket.SendAsync(new ArraySegment<byte>(json), WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            sendLock.Release();
        }
    }

    private bool IsAuthorized(string authorizationHeader)
    {
        if (credential is null ||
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
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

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
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(temporaryPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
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

        string? actualInstanceId;
        try
        {
            await using (var stream = File.OpenRead(discoveryPath))
            {
                var document = await JsonSerializer.DeserializeAsync<DiscoveryDocument>(stream, JsonOptions)
                    .ConfigureAwait(false);
                actualInstanceId = document?.InstanceId;
            }

            if (actualInstanceId == expectedInstanceId && File.Exists(discoveryPath))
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

    private void SetStatus(IntegrationHostStatus next)
    {
        Volatile.Write(ref status, next);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record HandshakeRequest(string Path, IReadOnlyDictionary<string, string> Headers);

    private sealed record DiscoveryDocument(
        string ProtocolId,
        int ProtocolMajor,
        int ProtocolMinor,
        string Endpoint,
        string Token,
        string InstanceId,
        int ProcessId,
        string ProcessStartTime);
}
