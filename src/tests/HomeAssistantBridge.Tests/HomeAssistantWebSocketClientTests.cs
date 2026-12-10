using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.WebSockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantWebSocketClientTests : IAsyncLifetime
{
    private static readonly JsonTypeInfo<JsonElement> Json =
        (JsonTypeInfo<JsonElement>)JsonSerializerOptions.Default.GetTypeInfo(typeof(JsonElement));

    private readonly FakeHomeAssistantWebSocket _server = new();
    private HomeAssistantWebSocketClient _client = null!;

    public Task InitializeAsync()
    {
        _client = Create();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _client.DisposeAsync();

    [Theory]
    [InlineData("https://ha.example.test", "wss://ha.example.test/api/websocket")]
    [InlineData("https://ha.example.test:8443/", "wss://ha.example.test:8443/api/websocket")]
    [InlineData("http://192.168.1.10:8123", "ws://192.168.1.10:8123/api/websocket")]
    [InlineData("https://example.test/ha/", "wss://example.test/ha/api/websocket")]
    public void Builds_websocket_uri_from_base_url(string baseUrl, string expected) =>
        Assert.Equal(new Uri(expected), HomeAssistantWebSocketClient.ToWebSocketUri(new Uri(baseUrl)));

    [Fact]
    public async Task Authenticates_and_returns_command_result()
    {
        _server.Results["ping_test"] = """{"answer":42}""";

        var result = await _client.SendCommandAsync("ping_test", Json);

        Assert.Equal(42, result.GetProperty("answer").GetInt32());
        Assert.Equal(new Uri("wss://ha.example.test/api/websocket"), Assert.Single(_server.ConnectedUris));
        var command = Assert.Single(_server.Current.Commands);
        Assert.Equal("ping_test", (string)command["type"]!);
    }

    [Fact]
    public async Task Reuses_connection_with_increasing_ids()
    {
        _server.Results["a"] = "1";

        for (var i = 0; i < 3; i++)
        {
            await _client.SendCommandAsync("a", Json);
        }

        Assert.Single(_server.Connections);
        Assert.Equal([1, 2, 3], _server.Current.Commands.Select(c => (int)c["id"]!));
    }

    [Fact]
    public async Task Concurrent_commands_each_get_their_own_result()
    {
        for (var i = 0; i < 20; i++)
        {
            _server.Results[$"cmd_{i}"] = i.ToString();
        }

        var results = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(i => _client.SendCommandAsync($"cmd_{i}", Json)));

        Assert.Equal(Enumerable.Range(0, 20), results.Select(r => r.GetInt32()));
        Assert.Single(_server.Connections);
        var ids = _server.Current.Commands.Select(c => (int)c["id"]!).ToList();
        Assert.Equal(ids.Order(), ids); // sent in increasing order
    }

    [Fact]
    public async Task Rejected_token_is_unauthorized()
    {
        await using var client = Create(token: "wrong");

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.SendCommandAsync("a", Json));

        Assert.Equal(SensorReadFailure.Unauthorized, ex.Failure);
        Assert.True(_server.Current.Disposed);
    }

    [Theory]
    [InlineData("unauthorized", SensorReadFailure.Unauthorized)]
    [InlineData("not_found", SensorReadFailure.NotFound)]
    [InlineData("unknown_error", SensorReadFailure.Transient)]
    [InlineData("invalid_format", SensorReadFailure.InvalidResponse)]
    public async Task Error_results_are_mapped(string code, SensorReadFailure expected)
    {
        _server.Errors["cmd"] = (code, "nope");

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => _client.SendCommandAsync("cmd", Json));

        Assert.Equal(expected, ex.Failure);
        Assert.Contains("nope", ex.Message);
    }

    [Fact]
    public async Task Unauthorized_command_hints_at_admin_user()
    {
        _server.Errors["config/device_registry/list"] = ("unauthorized", "Unauthorized");

        var ex = await Assert.ThrowsAsync<SensorReadException>(
            () => _client.SendCommandAsync("config/device_registry/list", Json));

        Assert.Contains("admin", ex.Message);
    }

    [Fact]
    public async Task Unknown_command_is_invalid_response()
    {
        var ex = await Assert.ThrowsAsync<SensorReadException>(() => _client.SendCommandAsync("no_such_command", Json));

        Assert.Equal(SensorReadFailure.InvalidResponse, ex.Failure);
    }

    [Fact]
    public async Task Connection_closed_while_waiting_is_transient_and_next_command_reconnects()
    {
        _server.Results["a"] = "1";
        await _client.SendCommandAsync("a", Json); // connect

        _server.Silent = true;
        var waiting = _client.SendCommandAsync("a", Json);
        await WaitUntil(() => _server.Current.Commands.Count == 2);
        _server.Current.Close();

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => waiting);
        Assert.Equal(SensorReadFailure.Transient, ex.Failure);

        _server.Silent = false;
        Assert.Equal(1, (await _client.SendCommandAsync("a", Json)).GetInt32());
        Assert.Equal(2, _server.Connections.Count);
        await WaitUntil(() => _server.Connections[0].Disposed); // disposed right after pending commands fail
    }

    [Fact]
    public async Task No_answer_within_timeout_is_transient()
    {
        await using var client = Create(timeoutSeconds: 1);
        _server.Silent = true;

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.SendCommandAsync("a", Json));

        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
        Assert.Contains("timed out", ex.Message);
    }

    [Fact]
    public async Task Late_result_after_timeout_is_ignored()
    {
        await using var client = Create(timeoutSeconds: 1);
        _server.Silent = true;
        await Assert.ThrowsAsync<SensorReadException>(() => client.SendCommandAsync("a", Json));

        _server.Current.Push("""{"id":1,"type":"result","success":true,"result":1}""");
        _server.Current.Push("""{"id":99,"type":"event","event":{}}""");
        _server.Current.Push("not json");
        _server.Silent = false;
        _server.Results["b"] = "2";

        Assert.Equal(2, (await client.SendCommandAsync("b", Json)).GetInt32());
        Assert.Single(_server.Connections);
    }

    [Fact]
    public async Task Caller_cancellation_propagates()
    {
        _server.Silent = true;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _client.SendCommandAsync("a", Json, cts.Token));
    }

    [Fact]
    public async Task Empty_result_is_invalid_response()
    {
        _server.Results["a"] = "null";

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => _client.SendCommandAsync("a", Json));

        Assert.Equal(SensorReadFailure.InvalidResponse, ex.Failure);
    }

    [Fact]
    public async Task Dispose_closes_connection_and_rejects_new_commands()
    {
        _server.Results["a"] = "1";
        await _client.SendCommandAsync("a", Json);

        await _client.DisposeAsync();

        Assert.True(_server.Current.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _client.SendCommandAsync("a", Json));
    }

    [Fact]
    public async Task A_subscription_streams_its_own_events_only()
    {
        _server.Results["subscribe_entities"] = "null";
        await using var events = _client
            .SubscribeAsync("subscribe_entities", writer => writer.WriteString("extra", "x"))
            .GetAsyncEnumerator();

        var first = events.MoveNextAsync();
        await WaitUntil(() => !_server.Current.Commands.IsEmpty);
        var command = Assert.Single(_server.Current.Commands);
        Assert.Equal("x", (string)command["extra"]!);
        var id = (int)command["id"]!;
        _server.Current.Push($$$"""{"id":{{{id + 1}}},"type":"event","event":{"other":true}}""");
        _server.Current.Push($$$"""{"id":{{{id}}},"type":"event","event":{"n":1}}""");
        _server.Current.Push($$$"""{"id":{{{id}}},"type":"event","event":{"n":2}}""");

        Assert.True(await first);
        Assert.Equal(1, events.Current.GetProperty("n").GetInt32());
        Assert.True(await events.MoveNextAsync());
        Assert.Equal(2, events.Current.GetProperty("n").GetInt32());
    }

    [Fact]
    public async Task A_dropped_connection_ends_the_subscription_as_transient()
    {
        _server.Results["subscribe_entities"] = "null";
        await using var events = _client.SubscribeAsync("subscribe_entities", _ => { }).GetAsyncEnumerator();
        var next = events.MoveNextAsync();
        await WaitUntil(() => !_server.Current.Commands.IsEmpty);

        _server.Current.Close();

        var ex = await Assert.ThrowsAsync<SensorReadException>(async () => await next);
        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
    }

    [Fact]
    public async Task Stopping_a_subscription_unsubscribes()
    {
        _server.Results["subscribe_entities"] = "null";
        _server.Results["unsubscribe_events"] = "null";
        using var stop = new CancellationTokenSource();
        var reading = Task.Run(async () =>
        {
            await foreach (var _ in _client.SubscribeAsync("subscribe_entities", _ => { }, stop.Token))
            {
            }
        });
        await WaitUntil(() => _server.Connections.Count > 0 && !_server.Current.Commands.IsEmpty);

        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);

        var unsubscribe = _server.Current.Commands.Last();
        Assert.Equal("unsubscribe_events", (string)unsubscribe["type"]!);
        Assert.Equal((int)_server.Current.Commands.First()["id"]!, (int)unsubscribe["subscription"]!);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private HomeAssistantWebSocketClient Create(string token = "test-token", int timeoutSeconds = 5) =>
        new(
            _server,
            Options.Create(new HomeAssistantOptions
            {
                BaseUrl = new Uri("https://ha.example.test"),
                Token = token,
                TimeoutSeconds = timeoutSeconds,
            }),
            NullLogger<HomeAssistantWebSocketClient>.Instance);
}
