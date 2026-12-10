using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Channels;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge.WebSockets;

/// <summary>
/// Client for the Home Assistant WebSocket API (<c>/api/websocket</c>), used for commands the REST API
/// does not offer, such as the device registry, and for subscriptions to state changes.
/// </summary>
/// <remarks>
/// <para>
/// One connection is shared by all callers. It is opened and authenticated on the first command and
/// re-opened on the next command after it drops. Commands may run concurrently: each gets a unique,
/// increasing id (as Home Assistant requires) and a background loop routes every result back to its caller,
/// and every event to the subscription it belongs to.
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
            var (_, result) = await ExecuteAsync(session, type, writeFields: null, events: null, timeout.Token);

            return result.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                ? Throw.EmptyCommandResult<T>(type)
                : result.Deserialize(resultTypeInfo)!;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Throw.CommandTimedOut<T>(type, options.Value.TimeoutSeconds, ex);
        }
        catch (WebSocketException ex)
        {
            return Throw.WebSocketFailed<T>(ex);
        }
        catch (JsonException ex)
        {
            return Throw.MalformedJson<T>(type, ex);
        }
    }

    /// <summary>
    /// Sends a subscription command (such as <c>subscribe_entities</c>) and streams the <c>event</c> of every message
    /// Home Assistant sends for it. Stopping the enumeration ends the subscription.
    /// </summary>
    /// <param name="type">The command type.</param>
    /// <param name="writeFields">Writes the command's fields besides <c>id</c> and <c>type</c>.</param>
    /// <param name="cancellationToken">Stops the stream.</param>
    /// <returns>The events, as long as the connection lasts.</returns>
    /// <exception cref="SensorReadException">
    /// Home Assistant refused the subscription, or the connection dropped (<see cref="SensorReadFailure.Transient"/>):
    /// subscribe again.
    /// </exception>
    public async IAsyncEnumerable<JsonElement> SubscribeAsync(
        string type,
        Action<Utf8JsonWriter> writeFields,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var events = Channel.CreateUnbounded<JsonElement>(new UnboundedChannelOptions { SingleReader = true });
        var (session, id) = await StartSubscriptionAsync(type, writeFields, events, cancellationToken);
        try
        {
            await foreach (var message in events.Reader.ReadAllAsync(cancellationToken))
            {
                yield return message;
            }
        }
        finally
        {
            session.Subscriptions.TryRemove(id, out _);
            await UnsubscribeAsync(session, id);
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
            ?? Throw.ClosedDuringAuthentication<string>();
        return JsonDocument.Parse(message);
    }

    private static void ExpectType(JsonDocument message, string expected)
    {
        var actual = GetString(message.RootElement, "type");
        if (actual != expected)
        {
            Throw.UnexpectedHandshake(actual, expected);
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

        return Throw.CommandRefusedFailure(failure, type, code ?? "error", message ?? "no message");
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

    private async Task<(Session Session, int Id)> StartSubscriptionAsync(
        string type,
        Action<Utf8JsonWriter> writeFields,
        Channel<JsonElement> events,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));

        try
        {
            var session = await EnsureConnectedAsync(timeout.Token);
            var (id, _) = await ExecuteAsync(session, type, writeFields, events, timeout.Token);
            return (session, id);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Throw.CommandTimedOut<(Session, int)>(type, options.Value.TimeoutSeconds, ex);
        }
        catch (WebSocketException ex)
        {
            return Throw.WebSocketFailed<(Session, int)>(ex);
        }
    }

    private async Task UnsubscribeAsync(Session session, int subscriptionId)
    {
        if (session.IsClosed || _disposed)
        {
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            await ExecuteAsync(
                session,
                "unsubscribe_events",
                writer => writer.WriteNumber("subscription", subscriptionId),
                events: null,
                timeout.Token);
        }
        catch (Exception ex) when (ex is SensorReadException or OperationCanceledException or WebSocketException)
        {
            // Home Assistant drops the subscription with the connection anyway.
            logger.WebSocketUnsubscribeFailed(subscriptionId, ex.Message);
        }
    }

    /// <summary>
    /// Sends one command and waits for its result. With <paramref name="events"/>, the command's events are routed there
    /// from before it is sent, so none is missed.
    /// </summary>
    private async Task<(int Id, JsonElement Result)> ExecuteAsync(
        Session session,
        string type,
        Action<Utf8JsonWriter>? writeFields,
        Channel<JsonElement>? events,
        CancellationToken cancellationToken)
    {
        var pending = new PendingCommand(type);
        int id;

        // Ids must reach Home Assistant in increasing order, so allocate and send under one lock.
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            id = ++_lastId;
            session.Pending[id] = pending;
            if (events is not null)
            {
                session.Subscriptions[id] = events;
            }

            // The receive loop may have drained Pending just before we added to it.
            if (session.IsClosed)
            {
                session.Pending.TryRemove(id, out _);
                session.Subscriptions.TryRemove(id, out _);
                Throw.ConnectionClosedRetry();
            }

            try
            {
                var command = Serialize(writer =>
                {
                    writer.WriteNumber("id", id);
                    writer.WriteString("type", type);
                    writeFields?.Invoke(writer);
                });
                await session.Connection.SendAsync(command, cancellationToken);
            }
            catch
            {
                session.Pending.TryRemove(id, out _);
                session.Subscriptions.TryRemove(id, out _);
                throw;
            }
        }
        finally
        {
            _sendLock.Release();
        }

        try
        {
            return (id, await pending.Completion.Task.WaitAsync(cancellationToken));
        }
        catch
        {
            session.Subscriptions.TryRemove(id, out _);
            throw;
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
                logger.WebSocketConnected(haVersion, uri);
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
                return Throw.WebSocketTokenRejected<string?>(GetString(reply.RootElement, "message") ?? "invalid token");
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
                    failure = Throw.ConnectionClosedFailure();
                    break;
                }

                Dispatch(session, message);
            }
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            failure = Throw.ClientStoppedFailure();
        }
        catch (Exception ex)
        {
            failure = Throw.ConnectionLostFailure(ex);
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

        foreach (var id in session.Subscriptions.Keys)
        {
            if (session.Subscriptions.TryRemove(id, out var events))
            {
                events.Writer.TryComplete(failure);
            }
        }

        if (!stopToken.IsCancellationRequested)
        {
            logger.WebSocketEnded(failure.Message);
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

                case "event" when root.TryGetProperty("id", out var eventId)
                                  && eventId.TryGetInt32(out var subscriptionId)
                                  && session.Subscriptions.TryGetValue(subscriptionId, out var events)
                                  && root.TryGetProperty("event", out var payload):
                    events.Writer.TryWrite(payload.Clone());
                    break;

                default:
                    // Pongs, and events of a subscription that has just ended.
                    logger.WebSocketMessageIgnored(GetString(root, "type"));
                    break;
            }
        }
        catch (JsonException ex)
        {
            logger.WebSocketMessageMalformed(ex);
        }
    }

    private sealed record PendingCommand(string Type)
    {
        public TaskCompletionSource<JsonElement> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>One authenticated connection, the commands waiting for results on it, and its subscriptions.</summary>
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

        public ConcurrentDictionary<int, Channel<JsonElement>> Subscriptions { get; } = new();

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
