using System.Net;
using System.Text.Json;
using HomeAssistantBridge.Abstractions;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class DevicesControllerTests(ApiFactory factory)
{
    [Fact]
    public async Task List_returns_devices_as_camel_case_json()
    {
        factory.DeviceCatalog.Handler = () =>
        [
            new Device(
                "d1",
                "Thermostat",
                "Acme",
                "T-1000",
                "Living room",
                [new DeviceEntity("sensor.living_temperature", "Temperature", "sensor", "temperature", "°C", "21.5")]),
        ];

        using var response = await factory.CreateClient().GetAsync("/api/v1/devices");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var device = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal("Thermostat", device.GetProperty("name").GetString());
        Assert.Equal("Living room", device.GetProperty("area").GetString());
        var entity = Assert.Single(device.GetProperty("entities").EnumerateArray());
        Assert.Equal("sensor.living_temperature", entity.GetProperty("entityId").GetString());
        Assert.Equal("21.5", entity.GetProperty("state").GetString());
    }

    [Fact]
    public async Task List_returns_empty_array_when_there_are_no_devices()
    {
        factory.DeviceCatalog.Handler = () => [];

        using var response = await factory.CreateClient().GetAsync("/api/v1/devices");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(SensorReadFailure.Transient, HttpStatusCode.ServiceUnavailable)]
    [InlineData(SensorReadFailure.Unauthorized, HttpStatusCode.BadGateway)]
    [InlineData(SensorReadFailure.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(SensorReadFailure.NotFound, HttpStatusCode.BadGateway)]
    public async Task List_maps_home_assistant_failures_to_gateway_problem_details(
        SensorReadFailure failure, HttpStatusCode expected)
    {
        factory.DeviceCatalog.Handler = () => throw new SensorReadException(failure, "HA-0009", "boom");

        using var response = await factory.CreateClient().GetAsync("/api/v1/devices");

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)expected, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("HA-0009", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("boom", json.RootElement.GetProperty("detail").GetString());
    }
}
