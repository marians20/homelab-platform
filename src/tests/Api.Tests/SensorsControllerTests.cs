using System.Net;
using System.Text.Json;
using HomeAssistantBridge.Abstractions;
using SensorCatalog;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class SensorsControllerTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task List_returns_sensors_with_their_current_values()
    {
        factory.SensorCatalog.List = () =>
        [
            new CatalogSensor(
                "kitchen-temperature",
                "sensor.kitchen_temperature",
                "Kitchen temperature",
                "Kitchen",
                Enabled: true,
                Missing: false,
                Seen,
                Seen,
                new SensorReading("kitchen-temperature", "21.5", 21.5, "°C", SensorStatus.Ok, Seen, Seen)),
            new CatalogSensor("attic-temperature", "sensor.attic_temperature", "Attic", null, true, Missing: true, Seen, Seen, null),
        ];

        using var response = await factory.CreateClient().GetAsync("/api/v1/sensors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var sensors = json.RootElement.EnumerateArray().ToList();
        Assert.Equal("kitchen-temperature", sensors[0].GetProperty("id").GetString());
        Assert.Equal(21.5, sensors[0].GetProperty("value").GetDouble());
        Assert.Equal("Ok", sensors[0].GetProperty("status").GetString());
        Assert.True(sensors[1].GetProperty("missing").GetBoolean());
        Assert.Equal(JsonValueKind.Null, sensors[1].GetProperty("value").ValueKind);
    }

    [Fact]
    public async Task Discover_returns_what_changed()
    {
        factory.SensorCatalog.Discover = () => new DiscoveryResult(Added: 2, Updated: 1, Missing: 0, Total: 5);

        using var response = await factory.CreateClient().PostAsync("/api/v1/sensors/discover", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetProperty("added").GetInt32());
        Assert.Equal(5, json.RootElement.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData(SensorReadFailure.Transient, HttpStatusCode.ServiceUnavailable)]
    [InlineData(SensorReadFailure.Unauthorized, HttpStatusCode.BadGateway)]
    public async Task Discover_maps_home_assistant_failures_to_gateway_problem_details(
        SensorReadFailure failure,
        HttpStatusCode expected)
    {
        factory.SensorCatalog.Discover = () => throw new SensorReadException(failure, "HA-0009", "boom");

        using var response = await factory.CreateClient().PostAsync("/api/v1/sensors/discover", null);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task History_returns_the_last_24_hours_with_gaps_where_the_sensor_was_unavailable()
    {
        factory.SensorReader.History = (_, _, _) =>
        [
            new HistoryPoint(Seen, "20.5", 20.5, SensorStatus.Ok),
            new HistoryPoint(Seen.AddHours(1), null, null, SensorStatus.Unavailable),
        ];

        using var response = await factory.CreateClient().GetAsync("/api/v1/sensors/kitchen-temperature/history");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (id, from, to) = factory.SensorReader.HistoryRequests[^1];
        Assert.Equal(new SensorId("kitchen-temperature"), id);
        Assert.Equal(TimeSpan.FromHours(24), to - from);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var points = json.RootElement.EnumerateArray().ToList();
        Assert.Equal(20.5, points[0].GetProperty("value").GetDouble());
        Assert.Equal(JsonValueKind.Null, points[1].GetProperty("value").ValueKind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(169)]
    public async Task History_rejects_a_period_out_of_range(int hours)
    {
        using var response = await factory.CreateClient().GetAsync($"/api/v1/sensors/kitchen-temperature/history?hours={hours}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task History_of_an_unknown_sensor_is_not_found()
    {
        factory.SensorReader.History = (id, _, _) =>
            throw new SensorReadException(SensorReadFailure.NotConfigured, "HA-0016", $"Sensor '{id}' is not mapped.", id);

        using var response = await factory.CreateClient().GetAsync("/api/v1/sensors/attic/history");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
