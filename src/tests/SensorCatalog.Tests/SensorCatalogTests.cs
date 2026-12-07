using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace SensorCatalog.Tests;

public sealed class SensorCatalogTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private readonly FakeDeviceCatalog _devices = new();
    private readonly FakeSensorReader _reader = new();
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task DiscoverAsync_adds_temperature_sensors_enabled_and_skips_the_rest()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_thermometer_temperature"));
        _devices.Devices.Add(new Device(
            "d2",
            "Bedroom thermostat",
            null,
            null,
            "Bedroom",
            [
                Temperature("sensor.termometru_dormitor_temperature"),
                new DeviceEntity("number.dormitor_comfort_temperature_min", "Comfort min", "number", "temperature", "°C", "19"),
                new DeviceEntity("sensor.termometru_dormitor_humidity", "Humidity", "sensor", "humidity", "%", "48"),
            ]));
        await using var services = await CreateAsync();

        var result = await Catalog(services).DiscoverAsync();

        Assert.Equal(new DiscoveryResult(Added: 2, Updated: 0, Missing: 0, Total: 2), result);
        var sensors = await Catalog(services).ListAsync();
        Assert.Equal(["termometru-dormitor-temperature", "kitchen-thermometer-temperature"], sensors.Select(s => s.Id.Value));
        Assert.All(sensors, s => Assert.True(s.Enabled));
        Assert.All(sensors, s => Assert.Equal(_time.Now, s.FirstSeenAt));
        Assert.Equal("Kitchen", sensors[1].Area);
    }

    [Fact]
    public async Task DiscoverAsync_flags_a_sensor_that_is_gone_and_clears_the_flag_when_it_returns()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_temperature"));
        _devices.Devices.Add(Thermostat("Office", "sensor.office_temperature"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();

        _devices.Devices.RemoveAt(1);
        var gone = await Catalog(services).DiscoverAsync();

        Assert.Equal(new DiscoveryResult(Added: 0, Updated: 0, Missing: 1, Total: 2), gone);
        Assert.True((await Find(services, "sensor.office_temperature")).Missing);

        _devices.Devices.Add(Thermostat("Office", "sensor.office_temperature"));
        _time.Now = _time.Now.AddHours(1);
        var back = await Catalog(services).DiscoverAsync();

        Assert.Equal(new DiscoveryResult(Added: 0, Updated: 1, Missing: 0, Total: 2), back);
        var office = await Find(services, "sensor.office_temperature");
        Assert.False(office.Missing);
        Assert.Equal(_time.Now, office.LastSeenAt);
    }

    [Fact]
    public async Task DiscoverAsync_keeps_a_disabled_sensor_disabled()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_temperature"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        await Update(services, "sensor.kitchen_temperature", s => s.SetProperty(x => x.Enabled, false));

        await Catalog(services).DiscoverAsync();

        Assert.False((await Find(services, "sensor.kitchen_temperature")).Enabled);
    }

    [Fact]
    public async Task GetPolledSensorIdsAsync_returns_enabled_sensors_that_are_not_missing()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_temperature"));
        _devices.Devices.Add(Thermostat("Office", "sensor.office_temperature"));
        _devices.Devices.Add(Thermostat("Attic", "sensor.attic_temperature"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        await Update(services, "sensor.attic_temperature", s => s.SetProperty(x => x.Enabled, false));
        _devices.Devices.RemoveAt(1);
        await Catalog(services).DiscoverAsync();

        var ids = await Catalog(services).GetPolledSensorIdsAsync();

        Assert.Equal([new SensorId("kitchen-temperature")], ids);
    }

    [Fact]
    public async Task ListAsync_reads_only_the_sensors_that_are_not_missing()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_temperature"));
        _devices.Devices.Add(Thermostat("Office", "sensor.office_temperature"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        _devices.Devices.RemoveAt(1);
        await Catalog(services).DiscoverAsync();

        var sensors = await Catalog(services).ListAsync();

        Assert.Equal([new SensorId("kitchen-temperature")], Assert.Single(_reader.Requests));
        Assert.Equal(21.5, sensors.Single(s => s.EntityId == "sensor.kitchen_temperature").Reading?.NumericValue);
        Assert.Null(sensors.Single(s => s.EntityId == "sensor.office_temperature").Reading);
    }

    [Fact]
    public async Task Entity_map_resolves_catalog_sensors_and_leaves_out_unknown_ids()
    {
        _devices.Devices.Add(Thermostat("Kitchen", "sensor.kitchen_temperature"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        var map = services.GetRequiredService<ISensorEntityMap>();

        var found = await map.FindEntityIdsAsync(["kitchen-temperature", "attic-temperature"]);

        Assert.Equal("sensor.kitchen_temperature", Assert.Single(found, x => x.Key == "kitchen-temperature").Value);
        Assert.Single(found);
    }

    private static ISensorCatalog Catalog(IServiceProvider services) => services.GetRequiredService<ISensorCatalog>();

    private static Device Thermostat(string area, string entityId) =>
        new($"device-{entityId}", $"{area} thermostat", null, null, area, [Temperature(entityId)]);

    private static DeviceEntity Temperature(string entityId) =>
        new(entityId, entityId, "sensor", "temperature", "°C", "21.5");

    private static async Task<Persistence.Entities.TemperatureSensor> Find(IServiceProvider services, string entityId)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        return await db.TemperatureSensors.AsNoTracking().SingleAsync(s => s.EntityId == entityId);
    }

    private static async Task Update(
        IServiceProvider services,
        string entityId,
        Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<Persistence.Entities.TemperatureSensor>> set)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.TemperatureSensors.Where(s => s.EntityId == entityId).ExecuteUpdateAsync(set);
    }

    private Task<ServiceProvider> CreateAsync() => postgres.CreateAsync(_devices, _reader, _time);
}
