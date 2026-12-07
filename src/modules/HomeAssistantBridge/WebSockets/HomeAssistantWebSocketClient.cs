using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge.WebSockets;

/// <summary>
/// Client for the Home Assistant WebSocket API (<c>/api/websocket</c>), used for commands the REST API
/// does not offer, such as the device registry.
/// </summary>
/// <remarks>
/// <para>
/// One connection is shared by all callers. It is opened and authenticated on the first command and
/// re-opened on the next command after it drops. Commands may run concurrently: each gets a unique,
/// increasing id (as Home Assistant requires) and a background loop routes every result back to its caller.
/// </para>
/// <para>
/// Every failure is surfaced as <see cref="SensorReadException"/>; caller cancellation stays an
/// <see cref="OperationCanceledException"/>. Each command, including connecting when needed, is limited
/// to <see cref="HomeAssistantOptions.TimeoutSeconds"/>.
/// </para>
/// </remarks>
internal sealed class HomeAssistantWebSocketClient(
    IWebSocketConnectionFactory connectionFactory,
    IOptions<HomeAssistantOptions> options,
    ILogger<HomeAssistantWebSocketClient> logger) : IAsyncDisposable
{
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private Session? _session;
    private int _lastId;
    private volatile bool _disposed;

    /// <summary>Sends a command without extra fields (e.g. <c>config/device_registry/list</c>) and returns its result.</summary>
    /// <typeparam name="T">The type the command's <c>result</c> is deserialized to.</typeparam>
    public async Task<T> SendCommandAsync<T>(
        string type,
        JsonTypeInfo<T> resultTypeInfo,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));

        try
        {
            var session = await EnsureConnectedAsync(timeout.Token);
            var result = await ExecuteAsync(session, type, timeout.Token);

            return result.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                ? throw new SensorReadException(
                    SensorReadFailure.InvalidResponse, $"Home Assistant returned an empty result for '{type}'.")
                : result.Deserialize(resultTypeInfo)!;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SensorReadException(
                SensorReadFailure.Transient,
                $"Home Assistant WebSocket command '{type}' timed out after {options.Value.TimeoutSeconds}s.",
                innerException: ex);
        }
        catch (WebSocketException ex)
        {
            throw new SensorReadException(
                SensorReadFailure.Transient, $"Home Assistant WebSocket connection failed: {ex.Message}", innerException: ex);
        }
        catch (JsonException ex)
        {
            throw new SensorReadException(
                SensorReadFailure.InvalidResponse, $"Home Assistant returned malformed JSON for '{type}'.", innerException: ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (Interlocked.Exchange(ref _session, null) is { } session)
        {
            await session.StopAsync();
        }
    }

    /// <summary><c>https://host/sub</c> → <c>wss://host/sub/api/websocket</c>; <c>http</c> → <c>ws</c>.</summary>
    internal static Uri ToWebSocketUri(Uri baseUrl)
    {
        var builder = new UriBuilder(baseUrl)
        {
            Scheme = baseUrl.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
            Query = string.Empty,
            Fragment = string.Empty,
        };
        builder.Path = builder.Path.TrimEnd('/') + "/api/websocket";
        return builder.Uri;
    }

    private static async Task<JsonDocument> ReceiveHandshakeAsync(IWebSocketConnection connection, CancellationToken cancellationToken)
    {
        var message = await connection.ReceiveAsync(cancellationToken)
            ?? throw new SensorReadException(
                SensorReadFailure.Transient, "Home Assistant closed the WebSocket connection during authentication.");
        return JsonDocument.Parse(message);
    }

    private static void ExpectType(JsonDocument message, string expected)
    {
        var actual = GetString(message.RootElement, "type");
        if (actual != expected)
        {
            throw new SensorReadException(
                SensorReadFailure.InvalidResponse,
                $"Unexpected Home Assistant WebSocket message '{actual}' during authentication (expected '{expected}').");
        }
    }

    private static SensorReadException ToException(string type, JsonElement root)
    {
        string? code = null, message = null;
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            code = GetString(error, "code");
            message = GetString(error, "message");
        }

        var failure = code switch
        {
            "unauthorized" or "not_allowed" => SensorReadFailure.Unauthorized,
            "not_found" => SensorReadFailure.NotFound,
            "timeout" or "unknown_error" or "home_assistant_error" => SensorReadFailure.Transient,
            _ => SensorReadFailure.InvalidResponse,
        };

        var hint = failure == SensorReadFailure.Unauthorized
            ? " Some commands (such as the registries) may require the token of an admin user."
            : string.Empty;

        return new SensorReadException(
            failure, $"Home Assistant refused '{type}': {code ?? "error"} - {message ?? "no message"}.{hint}");
    }

    private static string? GetString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Serialize(Action<Utf8JsonWriter> writeProperties)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writeProperties(writer);
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private async Task<JsonElement> ExecuteAsync(Session session, string type, CancellationToken cancellationToken)
    {
        var pending = new PendingCommand(type);
        int id;

        // Ids must reach Home Assistant in increasing order, so allocate and send under one lock.
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            id = ++_lastId;
            session.Pending[id] = pending;

            // The receive loop may have drained Pending just before we added to it.
            if (session.IsClosed)
            {
                session.Pending.TryRemove(id, out _);
                throw new SensorReadException(
                    SensorReadFailure.Transient, "Home Assistant WebSocket connection closed; retry the command.");
            }

            try
            {
                var command = Serialize(writer =>
                {
                    writer.WriteNumber("id", id);
                    writer.WriteString("type", type);
                });
                await session.Connection.SendAsync(command, cancellationToken);
            }
            catch
            {
                session.Pending.TryRemove(id, out _);
                throw;
            }
        }
        finally
        {
            _sendLock.Release();
        }

        try
        {
            return await pending.Completion.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            session.Pending.TryRemove(id, out _);
        }
    }

    private async Task<Session> EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _session) is { } current)
        {
            return current;
        }

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            if (_session is { } existing)
            {
                return existing;
            }

            ObjectDisposedException.ThrowIf(_disposed, this);

            var uri = ToWebSocketUri(options.Value.BaseUrl!);
            var connection = await connectionFactory.ConnectAsync(uri, cancellationToken);
            try
            {
                var haVersion = await AuthenticateAsync(connection, cancellationToken);
                logger.LogInformation("Connected to Home Assistant {Version} WebSocket API at {Uri}", haVersion, uri);
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }

            var session = new Session(connection);
            session.Start(ReceiveLoopAsync);
            _session = session;
            return session;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    /// <summary>Runs the handshake: <c>auth_required</c> → send token → <c>auth_ok</c> / <c>auth_invalid</c>.</summary>
    private async Task<string?> AuthenticateAsync(IWebSocketConnection connection, CancellationToken cancellationToken)
    {
        using (var hello = await ReceiveHandshakeAsync(connection, cancellationToken))
        {
            ExpectType(hello, "auth_required");
        }

        var auth = Serialize(writer =>
        {
            writer.WriteString("type", "auth");
            writer.WriteString("access_token", options.Value.Token);
        });
        await connection.SendAsync(auth, cancellationToken);

        using var reply = await ReceiveHandshakeAsync(connection, cancellationToken);
        switch (GetString(reply.RootElement, "type"))
        {
            case "auth_ok":
                return GetString(reply.RootElement, "ha_version");
            case "auth_invalid":
                throw new SensorReadException(
                    SensorReadFailure.Unauthorized,
                    $"Home Assistant rejected the access token over WebSocket: {GetString(reply.RootElement, "message") ?? "invalid token"}. Check HomeAssistant:Token.");
            default:
                ExpectType(reply, "auth_ok");
                return null;
        }
    }

    private async Task ReceiveLoopAsync(Session session, CancellationToken stopToken)
    {
        SensorReadException failure;
        try
        {
            while (true)
            {
                var message = await session.Connection.ReceiveAsync(stopToken);
                if (message is null)
                {
                    failure = new SensorReadException(
                        SensorReadFailure.Transient, "Home Assistant closed the WebSocket connection.");
                    break;
                }

                Dispatch(session, message);
            }
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            failure = new SensorReadException(SensorReadFailure.Transient, "The Home Assistant WebSocket client was stopped.");
        }
        catch (Exception ex)
        {
            failure = new SensorReadException(
                SensorReadFailure.Transient, $"Home Assistant WebSocket connection lost: {ex.Message}", innerException: ex);
        }

        // Let the next command reconnect, and fail everything still waiting on this connection.
        session.IsClosed = true;
        Interlocked.CompareExchange(ref _session, null, session);
        foreach (var id in session.Pending.Keys)
        {
            if (session.Pending.TryRemove(id, out var pending))
            {
                pending.Completion.TrySetException(failure);
            }
        }

        if (!stopToken.IsCancellationRequested)
        {
            logger.LogWarning("Home Assistant WebSocket connection ended: {Reason}", failure.Message);
        }

        await session.Connection.DisposeAsync();
    }

    private void Dispatch(Session session, string message)
    {
        try
        {
            using var document = JsonDocument.Parse(message);
            var root = document.RootElement;

            switch (GetString(root, "type"))
            {
                case "result" when root.TryGetProperty("id", out var idElement)
                                   && idElement.TryGetInt32(out var id)
                                   && session.Pending.TryRemove(id, out var pending):
                    if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True)
                    {
                        pending.Completion.TrySetResult(
                            root.TryGetProperty("result", out var result) ? result.Clone() : default);
                    }
                    else
                    {
                        pending.Completion.TrySetException(ToException(pending.Type, root));
                    }

                    break;

                case "result":
                    // Caller already gave up (timeout/cancellation).
                    break;

                default:
                    // Events and pongs: nothing subscribes yet.
                    logger.LogDebug("Ignoring Home Assistant WebSocket message of type {Type}", GetString(root, "type"));
                    break;
            }
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Ignoring malformed Home Assistant WebSocket message");
        }
    }

    private sealed record PendingCommand(string Type)
    {
        public TaskCompletionSource<JsonElement> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>One authenticated connection and the commands waiting for results on it.</summary>
    private sealed class Session(IWebSocketConnection connection)
    {
        private readonly CancellationTokenSource _stop = new();
        private Task _receiveLoop = Task.CompletedTask;
        private volatile bool _isClosed;

        /// <summary>Set by the receive loop once it stops; no further results will arrive.</summary>
        public bool IsClosed
        {
            get => _isClosed;
            set => _isClosed = value;
        }

        public IWebSocketConnection Connection { get; } = connection;

        public ConcurrentDictionary<int, PendingCommand> Pending { get; } = new();

        public void Start(Func<Session, CancellationToken, Task> receiveLoop) =>
            _receiveLoop = Task.Run(() => receiveLoop(this, _stop.Token));

        public async Task StopAsync()
        {
            await _stop.CancelAsync();
            await _receiveLoop; // the loop fails pending commands and disposes the connection
            _stop.Dispose();
        }
    }
}
