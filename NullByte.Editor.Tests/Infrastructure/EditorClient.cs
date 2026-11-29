using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NullByte.Editor.Tests.Infrastructure;

/// <summary>A stand-in for the VS Code extension: a WebSocket client that sends JSON and reads JSON.</summary>
internal sealed class EditorClient : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly ClientWebSocket socket = new();

    private EditorClient() { }

    public static async Task<EditorClient> ConnectAsync(string url, string token)
    {
        var client = new EditorClient();
        client.socket.Options.SetRequestHeader("Authorization", $"Bearer {token}");

        using var timeout = new CancellationTokenSource(Timeout);
        await client.socket.ConnectAsync(new Uri(url), timeout.Token);

        return client;
    }

    public async Task SendAsync(object request)
    {
        using var timeout = new CancellationTokenSource(Timeout);

        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(request), WebSocketMessageType.Text, true, timeout.Token);
    }

    /// <summary>Reads messages until one satisfies the predicate. Messages before it (events, say) are skipped.</summary>
    public async Task<JsonObject> ReceiveAsync(Func<JsonObject, bool> predicate)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var buffer = new byte[8192];

        while (true)
        {
            using var message = new MemoryStream();
            ValueWebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);

                if (result.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("The server closed the connection.");

                message.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            var json = JsonNode.Parse(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length))!.AsObject();

            if (predicate(json))
                return json;
        }
    }

    public Task<JsonObject> ReceiveEventAsync(string name)
        => ReceiveAsync(message => message["event"]?.GetValue<string>() == name);

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                using var timeout = new CancellationTokenSource(Timeout);
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The server may already have gone away.
        }
        finally
        {
            socket.Dispose();
        }
    }
}
