using System.Net;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantClientTests
{
    // Shape matches Home Assistant's GET /api/states/{entity_id}.
    // TODO: replace with a response captured from the real instance.
    private const string TemperatureStateJson = """
        {
          "entity_id": "sensor.living_room_temperature",
          "state": "21.4",
          "attributes": {
            "state_class": "measurement",
            "unit_of_measurement": "°C",
            "device_class": "temperature",
            "friendly_name": "Living room temperature"
          },
          "last_changed": "2026-11-30T09:12:44.123456+00:00",
          "last_reported": "2026-11-30T09:15:01.000000+00:00",
          "last_updated": "2026-11-30T09:12:44.123456+00:00",
          "context": { "id": "01JDX0000000000000000000", "parent_id": null, "user_id": null }
        }
        """;

    [Fact]
    public async Task GetStateAsync_parses_state_and_sends_bearer_token()
    {
        var (client, handler) = Create(FakeHttpMessageHandler.Json(TemperatureStateJson));

        var state = await client.GetStateAsync("sensor.living_room_temperature");

        Assert.NotNull(state);
        Assert.Equal("sensor.living_room_temperature", state.EntityId);
        Assert.Equal("21.4", state.State);
        Assert.Equal("°C", state.Attributes!["unit_of_measurement"].GetString());
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 9, 12, 44, TimeSpan.Zero).AddTicks(1234560), state.LastChanged);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://ha.example.test/api/states/sensor.living_room_temperature", request.RequestUri!.ToString());
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("test-token", request.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task GetStateAsync_preserves_base_url_sub_path()
    {
        var (client, handler) = Create(FakeHttpMessageHandler.Json(TemperatureStateJson), "https://example.test/ha");

        await client.GetStateAsync("sensor.x");

        Assert.Equal("https://example.test/ha/api/states/sensor.x", handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task GetStateAsync_returns_null_when_entity_does_not_exist()
    {
        var (client, _) = Create(FakeHttpMessageHandler.Status(HttpStatusCode.NotFound));

        Assert.Null(await client.GetStateAsync("sensor.missing"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, SensorReadFailure.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, SensorReadFailure.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError, SensorReadFailure.Transient)]
    [InlineData(HttpStatusCode.BadGateway, SensorReadFailure.Transient)]
    [InlineData(HttpStatusCode.ServiceUnavailable, SensorReadFailure.Transient)]
    [InlineData(HttpStatusCode.TooManyRequests, SensorReadFailure.Transient)]
    [InlineData(HttpStatusCode.BadRequest, SensorReadFailure.InvalidResponse)]
    public async Task GetStateAsync_maps_error_status_codes(HttpStatusCode status, SensorReadFailure expected)
    {
        var (client, _) = Create(FakeHttpMessageHandler.Status(status));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.GetStateAsync("sensor.x"));

        Assert.Equal(expected, ex.Failure);
    }

    [Fact]
    public async Task GetStateAsync_maps_network_error_to_transient()
    {
        var (client, _) = Create(FakeHttpMessageHandler.Throws(new HttpRequestException("connection refused")));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.GetStateAsync("sensor.x"));

        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task GetStateAsync_maps_http_timeout_to_transient()
    {
        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        var (client, _) = Create(handler, timeoutSeconds: 1);

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.GetStateAsync("sensor.x"));

        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
    }

    [Fact]
    public async Task GetStateAsync_propagates_caller_cancellation()
    {
        var (client, _) = Create(new FakeHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        }));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetStateAsync("sensor.x", cts.Token));
    }

    [Fact]
    public async Task GetStateAsync_maps_malformed_json_to_invalid_response()
    {
        var (client, _) = Create(FakeHttpMessageHandler.Json("<html>not json</html>"));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.GetStateAsync("sensor.x"));

        Assert.Equal(SensorReadFailure.InvalidResponse, ex.Failure);
    }

    [Fact]
    public async Task PingAsync_succeeds_when_api_is_running()
    {
        var (client, handler) = Create(FakeHttpMessageHandler.Json("""{"message":"API running."}"""));

        await client.PingAsync();

        Assert.Equal("https://ha.example.test/api/", handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task PingAsync_throws_unauthorized_for_bad_token()
    {
        var (client, _) = Create(FakeHttpMessageHandler.Status(HttpStatusCode.Unauthorized));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => client.PingAsync());

        Assert.Equal(SensorReadFailure.Unauthorized, ex.Failure);
        Assert.Equal(Errors.Error.TokenRejected.Code, ex.Code);
    }

    [Fact]
    public async Task GetStatesAsync_below_the_threshold_reads_each_entity_once_and_leaves_unknown_ones_out()
    {
        var (client, handler) = Create(StatesOf(["sensor.a", "sensor.b"]));

        var states = await client.GetStatesAsync(["sensor.a", "sensor.b", "sensor.a", "sensor.gone"]);

        Assert.Equal(["sensor.a", "sensor.b"], states.Keys.Order());
        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.NotEqual("/api/states", r.RequestUri!.AbsolutePath));
    }

    [Fact]
    public async Task GetStatesAsync_from_the_threshold_reads_every_state_once_and_keeps_the_asked_ones()
    {
        var asked = Enumerable.Range(1, HomeAssistantClient.BulkThreshold).Select(i => $"sensor.s{i}").ToList();
        var (client, handler) = Create(StatesOf([.. asked, "sensor.other"]));

        var states = await client.GetStatesAsync(asked);

        Assert.Equal(asked.Order(), states.Keys.Order());
        Assert.Equal("/api/states", Assert.Single(handler.Requests).RequestUri!.AbsolutePath);
    }

    /// <summary>A fake Home Assistant knowing <paramref name="entityIds"/>, each with state "1".</summary>
    private static FakeHttpMessageHandler StatesOf(IReadOnlyCollection<string> entityIds)
    {
        static string StateJson(string id) =>
            $$"""{"entity_id":"{{id}}","state":"1","attributes":{},"last_changed":"2026-12-08T09:00:00+00:00","last_updated":"2026-12-08T09:00:00+00:00"}""";

        return new FakeHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var id = path.StartsWith("/api/states/", StringComparison.Ordinal) ? path["/api/states/".Length..] : null;
            var json = id is null
                ? $"[{string.Join(',', entityIds.Select(StateJson))}]"
                : entityIds.Contains(id) ? StateJson(id) : null;
            return Task.FromResult(json is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
        });
    }

    private static (HomeAssistantClient Client, FakeHttpMessageHandler Handler) Create(
        FakeHttpMessageHandler handler,
        string baseUrl = "https://ha.example.test",
        int timeoutSeconds = 10)
    {
        // No resilience pipeline here: these tests cover the client's own mapping.
        // HttpClient.Timeout stands in for any timeout surfacing as OperationCanceledException.
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        ServiceCollectionExtensions.ConfigureHttpClient(http, new HomeAssistantOptions
        {
            BaseUrl = new Uri(baseUrl),
            Token = "test-token",
        });
        return (new HomeAssistantClient(http), handler);
    }
}
