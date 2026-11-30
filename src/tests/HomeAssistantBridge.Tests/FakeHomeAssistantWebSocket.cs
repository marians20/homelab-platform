using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using HomeAssistantBridge.WebSockets;

namespace HomeAssistantBridge.Tests;

/// <summary>
/// In-memory stand-in for Home Assistant's <c>/api/websocket</c>: runs the auth handshake and answers
/// commands from <see cref="Results"/> / <see cref="Errors"/>.
/// </summary>
internal sealed class FakeHomeAssistantWebSocket : IWebSocketConnectionFactory
{
    public string ValidToken { get; set; } = "test-token";

    /// <summary>Command type → JSON of the <c>result</c> field.</summary>
    public ConcurrentDictionary<string, string> Results { get; } = new();

    /// <summary>Command type → (error code, message).</summary>
    public ConcurrentDictionary<string, (string Code, string Message)> Errors { get; } = new();

    /// <summary>When set, commands are recorded but never answered.</summary>
    public bool Silent { get; set; }

    public List<Uri> ConnectedUris { get; } = [];

    public List<FakeConnection> Connections { get; } = [];

    public FakeConnection Current => Connections[^1];

    public Task<IWebSocketConnection> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        lock (Connections)
        {
            ConnectedUris.Add(uri);
            var connection = new FakeConnection(this);
            Connections.Add(connection);
            return Task.FromResult<IWebSocketConnection>(connection);
        }
    }

    internal sealed class FakeConnection : IWebSocketConnection
    {
        private readonly FakeHomeAssistantWebSocket _server;
        private readonly Channel<string?> _toClient = Channel.CreateUnbounded<string?>();
        private bool _authenticated;

        public FakeConnection(FakeHomeAssistantWebSocket server)
        {
            _server = server;
            Push("""{"type":"auth_required","ha_version":"2026.11.0"}""");
        }

        public ConcurrentQueue<JsonObject> Commands { get; } = new();

        public bool Disposed { get; private set; }

        /// <summary>Simulates Home Assistant closing the connection.</summary>
        public void Close() => _toClient.Writer.TryWrite(null);

        /// <summary>Sends an arbitrary message to the client.</summary>
        public void Push(string json) => _toClient.Writer.TryWrite(json);

        public Task SendAsync(string message, CancellationToken cancellationToken)
        {
            var json = JsonNode.Parse(message)!.AsObject();
            var type = (string)json["type"]!;

            if (!_authenticated)
            {
                if (type == "auth" && (string?)json["access_token"] == _server.ValidToken)
                {
                    _authenticated = true;
                    Push("""{"type":"auth_ok","ha_version":"2026.11.0"}""");
                }
                else
                {
                    Push("""{"type":"auth_invalid","message":"Invalid access token or password"}""");
                    Close();
                }

                return Task.CompletedTask;
            }

            Commands.Enqueue(json);
            var id = (int)json["id"]!;

            if (_server.Silent)
            {
                return Task.CompletedTask;
            }

            if (_server.Errors.TryGetValue(type, out var error))
            {
                Push(new JsonObject
                {
                    ["id"] = id,
                    ["type"] = "result",
                    ["success"] = false,
                    ["error"] = new JsonObject { ["code"] = error.Code, ["message"] = error.Message },
                }.ToJsonString());
            }
            else if (_server.Results.TryGetValue(type, out var result))
            {
                Push($$"""{"id":{{id}},"type":"result","success":true,"result":{{result}}}""");
            }
            else
            {
                Push($$$"""{"id":{{{id}}},"type":"result","success":false,"error":{"code":"unknown_command","message":"Unknown command."}}""");
            }

            return Task.CompletedTask;
        }

        public async Task<string?> ReceiveAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _toClient.Reader.ReadAsync(cancellationToken);
            }
            catch (ChannelClosedException)
            {
                return null;
            }
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            _toClient.Writer.TryComplete();
            return ValueTask.CompletedTask;
        }
    }
}
