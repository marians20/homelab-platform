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
        factory.SensorCatalog.Discover = () => throw new SensorReadException(failure, "boom");

        using var response = await factory.CreateClient().PostAsync("/api/v1/sensors/discover", null);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
