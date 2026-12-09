using System.Net;
using System.Text;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantSensorReaderTests
{
    private static readonly Dictionary<string, string> SensorMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["living-room.temperature"] = "sensor.living_room_temperature",
        ["living-room.humidity"] = "sensor.living_room_humidity",
        ["boiler.power"] = "sensor.boiler_power",
        ["front-door"] = "binary_sensor.front_door",
        ["ghost"] = "sensor.does_not_exist",
    };

    // Entities "present" on the fake Home Assistant instance.
    private static readonly Dictionary<string, string> HaEntities = new()
    {
        ["sensor.living_room_temperature"] = StateJson("sensor.living_room_temperature", "21.4", "°C"),
        ["sensor.living_room_humidity"] = StateJson("sensor.living_room_humidity", "48", "%"),
        ["sensor.boiler_power"] = StateJson("sensor.boiler_power", "unavailable", "W"),
        ["binary_sensor.front_door"] = StateJson("binary_sensor.front_door", "off", null),
        ["sensor.unrelated"] = StateJson("sensor.unrelated", "1", null),
    };

    [Fact]
    public async Task GetAsync_resolves_logical_id_and_maps_reading()
    {
        var (reader, handler) = Create();

        var reading = await reader.GetAsync("living-room.temperature");

        Assert.Equal(new SensorId("living-room.temperature"), reading.Id);
        Assert.Equal(21.4, reading.NumericValue);
        Assert.Equal("°C", reading.Unit);
        Assert.Equal(SensorStatus.Ok, reading.Status);
        Assert.EndsWith("/api/states/sensor.living_room_temperature", Assert.Single(handler.Requests).RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetAsync_logical_id_lookup_is_case_insensitive()
    {
        var (reader, _) = Create();

        var reading = await reader.GetAsync("Living-Room.Temperature");

        Assert.Equal(21.4, reading.NumericValue);
    }

    [Fact]
    public async Task GetAsync_returns_unavailable_reading_rather_than_throwing()
    {
        var (reader, _) = Create();

        var reading = await reader.GetAsync("boiler.power");

        Assert.Equal(SensorStatus.Unavailable, reading.Status);
        Assert.Null(reading.NumericValue);
    }

    [Fact]
    public async Task GetAsync_unmapped_sensor_fails_without_calling_home_assistant()
    {
        var (reader, handler) = Create();

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetAsync("attic.temperature"));

        Assert.Equal(SensorReadFailure.NotConfigured, ex.Failure);
        Assert.Equal(Errors.Error.SensorNotMapped.Code, ex.Code);
        Assert.Equal(new SensorId("attic.temperature"), ex.SensorId);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetAsync_unknown_entity_is_not_found()
    {
        var (reader, _) = Create();

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetAsync("ghost"));

        Assert.Equal(SensorReadFailure.NotFound, ex.Failure);
        Assert.Equal(new SensorId("ghost"), ex.SensorId);
        Assert.Contains("sensor.does_not_exist", ex.Message);
    }

    [Fact]
    public async Task GetAsync_attaches_sensor_id_to_client_failures()
    {
        var (reader, _) = Create(FakeHttpMessageHandler.Status(HttpStatusCode.Unauthorized));

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetAsync("boiler.power"));

        Assert.Equal(SensorReadFailure.Unauthorized, ex.Failure);
        Assert.Equal(new SensorId("boiler.power"), ex.SensorId);
    }

    [Fact]
    public async Task GetManyAsync_empty_input_makes_no_calls()
    {
        var (reader, handler) = Create();

        Assert.Empty(await reader.GetManyAsync([]));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetManyAsync_below_threshold_fetches_each_sensor_and_keeps_order()
    {
        var (reader, handler) = Create();

        var readings = await reader.GetManyAsync(["living-room.humidity", "living-room.temperature", "living-room.humidity"]);

        Assert.Equal(["living-room.humidity", "living-room.temperature", "living-room.humidity"], readings.Select(r => r.Id.Value));
        Assert.Equal([48d, 21.4, 48d], readings.Select(r => r.NumericValue!.Value));
        Assert.Equal(2, handler.Requests.Count); // duplicates fetched once
        Assert.All(handler.Requests, r => Assert.NotEqual("/api/states", r.RequestUri!.AbsolutePath));
    }

    [Fact]
    public async Task GetManyAsync_at_threshold_uses_single_bulk_request()
    {
        var (reader, handler) = Create();
        SensorId[] ids = ["front-door", "living-room.temperature", "boiler.power", "living-room.humidity"];
        Assert.Equal(HomeAssistantSensorReader.BulkThreshold, ids.Length);

        var readings = await reader.GetManyAsync(ids);

        Assert.Equal(ids, readings.Select(r => r.Id));
        Assert.Equal(["off", "21.4", null, "48"], readings.Select(r => r.RawValue));
        Assert.Equal("/api/states", Assert.Single(handler.Requests).RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetManyAsync_unmapped_sensor_fails_before_any_request()
    {
        var (reader, handler) = Create();

        var ex = await Assert.ThrowsAsync<SensorReadException>(
            () => reader.GetManyAsync(["living-room.temperature", "attic.temperature"]));

        Assert.Equal(SensorReadFailure.NotConfigured, ex.Failure);
        Assert.Equal(new SensorId("attic.temperature"), ex.SensorId);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(1)] // individual path
    [InlineData(4)] // bulk path
    public async Task GetManyAsync_missing_entity_fails_whole_call(int count)
    {
        var (reader, _) = Create();
        var ids = new SensorId[] { "living-room.temperature", "living-room.humidity", "front-door" }
            .Take(count - 1)
            .Append("ghost");

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetManyAsync(ids));

        Assert.Equal(SensorReadFailure.NotFound, ex.Failure);
        Assert.Equal(new SensorId("ghost"), ex.SensorId);
    }

    [Fact]
    public async Task GetManyAsync_resolves_unconfigured_ids_through_the_entity_maps()
    {
        var map = new FakeSensorEntityMap(new() { ["catalog.humidity"] = "sensor.living_room_humidity" });
        var (reader, _) = Create(maps: [map]);

        var readings = await reader.GetManyAsync(["living-room.temperature", "catalog.humidity"]);

        Assert.Equal([21.4, 48], readings.Select(r => r.NumericValue));
        Assert.Equal([new SensorId("catalog.humidity")], Assert.Single(map.Calls));
    }

    [Fact]
    public async Task GetAsync_configuration_wins_over_the_entity_maps()
    {
        var map = new FakeSensorEntityMap(new() { ["living-room.temperature"] = "sensor.unrelated" });
        var (reader, _) = Create(maps: [map]);

        var reading = await reader.GetAsync("living-room.temperature");

        Assert.Equal(21.4, reading.NumericValue);
        Assert.Empty(map.Calls);
    }

    [Fact]
    public async Task GetAsync_id_unknown_to_configuration_and_maps_is_not_configured()
    {
        var (reader, handler) = Create(maps: [new FakeSensorEntityMap([])]);

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => reader.GetAsync("attic.temperature"));

        Assert.Equal(SensorReadFailure.NotConfigured, ex.Failure);
        Assert.Empty(handler.Requests);
    }

    private static string StateJson(string entityId, string state, string? unit) => $$"""
        {
          "entity_id": "{{entityId}}",
          "state": "{{state}}",
          "attributes": {{(unit is null ? "{}" : $$"""{ "unit_of_measurement": "{{unit}}" }""")}},
          "last_changed": "2026-11-30T09:00:00+00:00",
          "last_updated": "2026-11-30T09:05:00+00:00"
        }
        """;

    /// <summary>Fake HA that serves /api/states and /api/states/{id} from <see cref="HaEntities"/>.</summary>
    private static FakeHttpMessageHandler FakeHomeAssistant() => new((request, _) =>
    {
        const string prefix = "/api/states";
        var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);

        string? body = path == prefix
            ? $"[{string.Join(',', HaEntities.Values)}]"
            : HaEntities.GetValueOrDefault(path[(prefix.Length + 1)..]);

        return Task.FromResult(body is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    });

    private static (ISensorReader Reader, FakeHttpMessageHandler Handler) Create(
        FakeHttpMessageHandler? handler = null,
        IEnumerable<ISensorEntityMap>? maps = null)
    {
        handler ??= FakeHomeAssistant();
        var options = new HomeAssistantOptions
        {
            BaseUrl = new Uri("https://ha.example.test"),
            Token = "test-token",
            Sensors = SensorMap,
        };
        var http = new HttpClient(handler);
        ServiceCollectionExtensions.ConfigureHttpClient(http, options);

        var reader = new HomeAssistantSensorReader(new HomeAssistantClient(http), new StaticOptionsMonitor(options), maps ?? []);
        return (reader, handler);
    }
}
