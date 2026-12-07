using System.Net;
using System.Text;
using System.Web;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Tests;

public sealed class SensorHistoryTests
{
    // Shape of GET /api/history/period/...?minimal_response&no_attributes:
    // first entry is a full state, the rest only state + last_changed.
    // TODO: replace with a response captured from the real instance.
    private const string HistoryJson = """
        [[
          {"entity_id":"sensor.living_room_temperature","state":"20.9","last_changed":"2026-11-30T07:41:12.000000+00:00","last_updated":"2026-11-30T07:41:12.000000+00:00"},
          {"state":"21.1","last_changed":"2026-11-30T08:15:00.000000+00:00"},
          {"state":"unavailable","last_changed":"2026-11-30T08:30:00.000000+00:00"},
          {"state":"21.4","last_changed":"2026-11-30T09:12:44.123456+00:00"}
        ]]
        """;

    private const string StateJson = """
        {"entity_id":"sensor.living_room_temperature","state":"21.4","attributes":{},"last_changed":"2026-11-30T09:12:44+00:00","last_updated":"2026-11-30T09:12:44+00:00"}
        """;

    private static readonly DateTimeOffset From = new(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Builds_history_request_with_encoded_utc_timestamps_and_flags()
    {
        var (reader, handler) = Create(FakeHomeAssistant(HistoryJson));
        var fromLocal = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.FromHours(2)); // = 08:00Z

        await reader.GetHistoryAsync("room.temp", fromLocal, To);

        var uri = Assert.Single(handler.Requests).RequestUri!;
        Assert.Equal("/api/history/period/2026-11-30T08:00:00.000000+00:00", Uri.UnescapeDataString(uri.AbsolutePath));
        Assert.Contains("%2B00%3A00", uri.AbsoluteUri); // '+' must not reach HA as a space

        var query = HttpUtility.ParseQueryString(uri.Query);
        Assert.Equal("sensor.living_room_temperature", query["filter_entity_id"]);
        Assert.Equal("2026-11-30T10:00:00.000000+00:00", query["end_time"]);
        Assert.Contains("minimal_response", query.GetValues(null)!);
        Assert.Contains("no_attributes", query.GetValues(null)!);
    }

    [Fact]
    public async Task Maps_minimal_response_entries_to_history_points()
    {
        var (reader, _) = Create(FakeHomeAssistant(HistoryJson));

        var points = await reader.GetHistoryAsync("room.temp", From, To);

        Assert.Equal(
            [
                new HistoryPoint(new DateTimeOffset(2026, 11, 30, 7, 41, 12, TimeSpan.Zero), "20.9", 20.9, SensorStatus.Ok),
                new HistoryPoint(new DateTimeOffset(2026, 11, 30, 8, 15, 0, TimeSpan.Zero), "21.1", 21.1, SensorStatus.Ok),
                new HistoryPoint(new DateTimeOffset(2026, 11, 30, 8, 30, 0, TimeSpan.Zero), null, null, SensorStatus.Unavailable),
                new HistoryPoint(new DateTimeOffset(2026, 11, 30, 9, 12, 44, TimeSpan.Zero).AddTicks(1234560), "21.4", 21.4, SensorStatus.Ok),
            ],
            points);
    }

    [Fact]
    public async Task Returns_points_oldest_first()
    {
        const string unordered = """
            [[
              {"state":"2","last_changed":"2026-11-30T09:00:00+00:00"},
              {"state":"1","last_changed":"2026-11-30T08:00:00+00:00"}
            ]]
            """;
        var (reader, _) = Create(FakeHomeAssistant(unordered));

        var points = await reader.GetHistoryAsync("room.temp", From, To);

        Assert.Equal(["1", "2"], points.Select(p => p.RawValue));
    }

    [Fact]
    public async Task Empty_history_for_existing_entity_returns_empty_list()
    {
        var (reader, handler) = Create(FakeHomeAssistant("[]"));

        Assert.Empty(await reader.GetHistoryAsync("room.temp", From, To));
        Assert.Equal(2, handler.Requests.Count); // history + existence check
    }

    [Fact]
    public async Task Empty_history_for_unknown_entity_is_not_found()
    {
        var (reader, _) = Create(FakeHomeAssistant("[]", entityExists: false));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetHistoryAsync("room.temp", From, To));

        Assert.Equal(SensorReadFailure.NotFound, ex.Failure);
        Assert.Equal(new SensorId("room.temp"), ex.SensorId);
    }

    [Fact]
    public async Task Entry_without_timestamp_is_invalid_response()
    {
        var (reader, _) = Create(FakeHomeAssistant("""[[{"state":"1"}]]"""));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetHistoryAsync("room.temp", From, To));

        Assert.Equal(SensorReadFailure.InvalidResponse, ex.Failure);
        Assert.Equal(new SensorId("room.temp"), ex.SensorId);
    }

    [Fact]
    public async Task Unmapped_sensor_fails_without_request()
    {
        var (reader, handler) = Create(FakeHomeAssistant(HistoryJson));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetHistoryAsync("attic.temp", From, To));

        Assert.Equal(SensorReadFailure.NotConfigured, ex.Failure);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Rejects_empty_or_inverted_range(int hours)
    {
        var (reader, handler) = Create(FakeHomeAssistant(HistoryJson));

        await Assert.ThrowsAsync<ArgumentException>(() => reader.GetHistoryAsync("room.temp", From, From.AddHours(hours)));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Server_error_is_transient_with_sensor_id()
    {
        var (reader, _) = Create(FakeHttpMessageHandler.Status(HttpStatusCode.InternalServerError));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetHistoryAsync("room.temp", From, To));

        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
        Assert.Equal(new SensorId("room.temp"), ex.SensorId);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>Fake HA: history answers <paramref name="historyJson"/>; state lookups succeed only if <paramref name="entityExists"/>.</summary>
    private static FakeHttpMessageHandler FakeHomeAssistant(string historyJson, bool entityExists = true) =>
        new((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.StartsWith("/api/history/period/")
            ? Json(historyJson)
            : entityExists ? Json(StateJson) : new HttpResponseMessage(HttpStatusCode.NotFound)));

    private static (ISensorReader Reader, FakeHttpMessageHandler Handler) Create(FakeHttpMessageHandler handler)
    {
        var options = new HomeAssistantOptions
        {
            BaseUrl = new Uri("https://ha.example.test"),
            Token = "test-token",
            Sensors = new(StringComparer.OrdinalIgnoreCase) { ["room.temp"] = "sensor.living_room_temperature" },
        };
        var http = new HttpClient(handler);
        ServiceCollectionExtensions.ConfigureHttpClient(http, options);
        return (new HomeAssistantSensorReader(new HomeAssistantClient(http), new StaticOptionsMonitor(options), []), handler);
    }
}
