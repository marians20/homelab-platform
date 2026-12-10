using System.Net.WebSockets;
using System.Text;

namespace HomeAssistantBridge.WebSockets;

/// <summary>A text-message WebSocket connection. Exists so the protocol logic can be tested without a server.</summary>
internal interface IWebSocketConnection : IAsyncDisposable
{
    Task SendAsync(string message, CancellationToken cancellationToken);

    /// <summary>Receives one complete text message, or <c>null</c> when the server closed the connection.</summary>
    Task<string?> ReceiveAsync(CancellationToken cancellationToken);
}

internal interface IWebSocketConnectionFactory
{
    Task<IWebSocketConnection> ConnectAsync(Uri uri, CancellationToken cancellationToken);
}

internal sealed class ClientWebSocketConnectionFactory : IWebSocketConnectionFactory
{
    public async Task<IWebSocketConnection> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
        // Without a pong in time the connection counts as dead, so a subscription fails instead of waiting forever.
        socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(30);
        try
        {
            await socket.ConnectAsync(uri, cancellationToken);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return new ClientWebSocketConnection(socket);
    }
}

internal sealed class ClientWebSocketConnection(ClientWebSocket socket) : IWebSocketConnection
{
    private readonly byte[] _buffer = new byte[16 * 1024];

    public Task SendAsync(string message, CancellationToken cancellationToken) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(message).AsMemory(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
            .AsTask();

    public async Task<string?> ReceiveAsync(CancellationToken cancellationToken)
    {
        // Registry lists can be hundreds of KB, split over many frames.
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(_buffer.AsMemory(), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            message.Write(_buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // Best effort: the connection is going away either way.
        }
        finally
        {
            socket.Dispose();
        }
    }
}
