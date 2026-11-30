using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.WebSockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantDeviceCatalogTests
{
    // Shapes of the WebSocket registry results (trimmed to relevant fields plus a few extra ones,
    // which must be ignored). TODO: replace with responses captured from the real instance.
    private const string DevicesJson = """
        [
          {"id":"dev-thermo","name":"Thermostat","name_by_user":"Living room thermostat","manufacturer":"Acme","model":"T-1000","area_id":"living_room","disabled_by":null,"sw_version":"1.2","identifiers":[["acme","t1"]]},
          {"id":"dev-door","name":"Door sensor","name_by_user":null,"manufacturer":"Aqara","model":"MCCGQ11LM","area_id":"hall","disabled_by":null},
          {"id":"dev-plug","name":"Plug","name_by_user":null,"manufacturer":null,"model":null,"area_id":null,"disabled_by":null},
          {"id":"dev-old","name":"Old sensor","name_by_user":null,"manufacturer":"Acme","model":"X","area_id":"hall","disabled_by":"user"}
        ]
        """;

    private const string EntitiesJson = """
        [
          {"entity_id":"sensor.thermostat_temperature","device_id":"dev-thermo","name":null,"original_name":"Temperature","disabled_by":null,"platform":"acme"},
          {"entity_id":"sensor.thermostat_humidity","device_id":"dev-thermo","name":null,"original_name":"Humidity","disabled_by":null},
          {"entity_id":"sensor.thermostat_signal","device_id":"dev-thermo","name":null,"original_name":"Signal","disabled_by":"integration"},
          {"entity_id":"binary_sensor.front_door","device_id":"dev-door","name":"Front door","original_name":"Door","disabled_by":null},
          {"entity_id":"switch.plug","device_id":"dev-plug","name":null,"original_name":null,"disabled_by":null},
          {"entity_id":"sensor.old","device_id":"dev-old","name":null,"original_name":"Old","disabled_by":null},
          {"entity_id":"input_boolean.guest_mode","device_id":null,"name":"Guest mode","original_name":null,"disabled_by":null}
        ]
        """;

    private const string AreasJson = """
        [
          {"area_id":"living_room","name":"Living room","picture":null},
          {"area_id":"hall","name":"Hall"}
        ]
        """;

    private const string StatesJson = """
        [
          {"entity_id":"sensor.thermostat_temperature","state":"21.4","attributes":{"unit_of_measurement":"°C","device_class":"temperature","friendly_name":"Living room thermostat Temperature"},"last_changed":"2026-11-30T09:00:00+00:00","last_updated":"2026-11-30T09:00:00+00:00"},
          {"entity_id":"sensor.thermostat_humidity","state":"48","attributes":{"unit_of_measurement":"%","device_class":"humidity","friendly_name":"Living room thermostat Humidity"},"last_changed":"2026-11-30T09:00:00+00:00","last_updated":"2026-11-30T09:00:00+00:00"},
          {"entity_id":"binary_sensor.front_door","state":"off","attributes":{"device_class":"door","friendly_name":"Front door"},"last_changed":"2026-11-30T09:00:00+00:00","last_updated":"2026-11-30T09:00:00+00:00"}
        ]
        """;

    private static FakeHomeAssistantWebSocket Server()
    {
        var server = new FakeHomeAssistantWebSocket();
        server.Results["config/device_registry/list"] = DevicesJson;
        server.Results["config/entity_registry/list"] = EntitiesJson;
        server.Results["config/area_registry/list"] = AreasJson;
        server.Results["get_states"] = StatesJson;
        return server;
    }

    private static ServiceProvider Build(FakeHomeAssistantWebSocket server)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HomeAssistant:BaseUrl"] = "https://ha.example.test",
            ["HomeAssistant:Token"] = "test-token",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddSingleton<IWebSocketConnectionFactory>(server); // before AddHomeAssistantBridge's TryAdd
        services.AddHomeAssistantBridge();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Lists_enabled_devices_with_entities_areas_and_states()
    {
        var server = Server();
        await using var sp = Build(server);

        var devices = await sp.GetRequiredService<IDeviceCatalog>().ListDevicesAsync();

        // Ordered by area (Hall, Living room, then no area), disabled device excluded.
        Assert.Equal(["Door sensor", "Living room thermostat", "Plug"], devices.Select(d => d.Name));

        var thermostat = devices[1];
        Assert.Equal("dev-thermo", thermostat.Id);
        Assert.Equal("Acme", thermostat.Manufacturer);
        Assert.Equal("T-1000", thermostat.Model);
        Assert.Equal("Living room", thermostat.Area);
        Assert.Equal(
            [
                new DeviceEntity("sensor.thermostat_humidity", "Living room thermostat Humidity", "sensor", "humidity", "%", "48"),
                new DeviceEntity("sensor.thermostat_temperature", "Living room thermostat Temperature", "sensor", "temperature", "°C", "21.4"),
            ],
            thermostat.Entities); // disabled entity excluded, ordered by entity id

        var door = Assert.Single(devices[0].Entities);
        Assert.Equal(new DeviceEntity("binary_sensor.front_door", "Front door", "binary_sensor", "door", null, "off"), door);

        var plug = devices[2];
        Assert.Null(plug.Area);
        Assert.Equal(new DeviceEntity("switch.plug", "switch.plug", "switch", null, null, null), Assert.Single(plug.Entities));
    }

    [Fact]
    public async Task Fetches_all_registries_over_one_connection()
    {
        var server = Server();
        await using var sp = Build(server);

        await sp.GetRequiredService<IDeviceCatalog>().ListDevicesAsync();

        Assert.Single(server.Connections);
        Assert.Equal(
            ["config/area_registry/list", "config/device_registry/list", "config/entity_registry/list", "get_states"],
            server.Current.Commands.Select(c => (string)c["type"]!).Order());
    }

    [Fact]
    public async Task Registry_refused_for_non_admin_token_is_unauthorized()
    {
        var server = Server();
        server.Errors["config/device_registry/list"] = ("unauthorized", "Unauthorized");
        await using var sp = Build(server);

        var ex = await Assert.ThrowsAsync<SensorReadException>(
            () => sp.GetRequiredService<IDeviceCatalog>().ListDevicesAsync());

        Assert.Equal(SensorReadFailure.Unauthorized, ex.Failure);
    }

    [Fact]
    public void Entities_without_matching_state_or_names_fall_back_to_entity_id() =>
        Assert.Equal(
            "sensor.x",
            HomeAssistantDeviceCatalog.Build(
                [new("d", "D", null, null, null, null, null)],
                [new("sensor.x", "d", null, " ", null)],
                [],
                [])[0].Entities[0].Name);
}
