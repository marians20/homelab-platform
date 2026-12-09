using ErrorReporting;
using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Entities;

namespace Actuators.Tests;

public sealed class ActuatorCatalogTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private readonly FakeDeviceCatalog _devices = new();
    private readonly FakeSwitchController _switches = new();
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task DiscoverAsync_adds_every_switch_without_a_kind_and_nothing_else()
    {
        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        _devices.Devices.Add(new Device(
            "tv",
            "Family Room TV",
            null,
            null,
            "Living Room",
            [
                new DeviceEntity("switch.tv_power", "Power", "switch", null, null, "on"),
                new DeviceEntity("light.ambilight", "Ambilight", "light", null, null, "on"),
                new DeviceEntity("media_player.tv", "TV", "media_player", "tv", null, "on"),
            ]));
        await using var services = await CreateAsync();

        var result = await Catalog(services).DiscoverAsync();

        Assert.Equal(new ActuatorDiscoveryResult(Added: 2, Updated: 0, Missing: 0, Total: 2), result);
        var actuators = await Catalog(services).ListAsync();
        Assert.Equal(["centrala", "tv-power"], actuators.Select(a => a.Id));
        Assert.All(actuators, a => Assert.Null(a.Kind));
        Assert.Equal("Kitchen", actuators[0].Area);
    }

    [Fact]
    public async Task DiscoverAsync_flags_a_switch_that_is_gone_and_keeps_its_kind_when_it_returns()
    {
        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        await Catalog(services).SetKindAsync("centrala", ActuatorKind.Boiler);

        _devices.Devices.Clear();
        Assert.Equal(new ActuatorDiscoveryResult(0, 0, 1, 1), await Catalog(services).DiscoverAsync());
        Assert.True(Assert.Single(await Catalog(services).ListAsync()).Missing);

        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        Assert.Equal(new ActuatorDiscoveryResult(0, 1, 0, 1), await Catalog(services).DiscoverAsync());
        var centrala = Assert.Single(await Catalog(services).ListAsync());
        Assert.False(centrala.Missing);
        Assert.Equal(ActuatorKind.Boiler, centrala.Kind);
    }

    [Fact]
    public async Task ListAsync_reads_the_states_of_the_switches_that_are_not_missing()
    {
        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        _devices.Devices.Add(Relay("Office", "switch.printer_plug", "Printer Plug"));
        _switches.States["switch.centrala"] = SwitchState.On;
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();
        _devices.Devices.RemoveAt(1);
        await Catalog(services).DiscoverAsync();

        var actuators = await Catalog(services).ListAsync();

        Assert.Equal(["switch.centrala"], _switches.StateRequests[^1]);
        Assert.Equal(SwitchState.On, actuators.Single(a => a.Id == "centrala").State);
        Assert.Null(actuators.Single(a => a.Id == "printer-plug").State);
    }

    [Fact]
    public async Task SetKindAsync_marks_the_boiler_and_can_clear_it()
    {
        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();

        Assert.Equal(ActuatorKind.Boiler, (await Catalog(services).SetKindAsync("centrala", ActuatorKind.Boiler)).Kind);
        Assert.Null((await Catalog(services).SetKindAsync("centrala", null)).Kind);
        Assert.Null(Assert.Single(await Catalog(services).ListAsync()).Kind);
    }

    [Fact]
    public async Task SwitchAsync_turns_the_switch_on_and_returns_its_new_state()
    {
        _devices.Devices.Add(Relay("Kitchen", "switch.centrala", "Centrala"));
        await using var services = await CreateAsync();
        await Catalog(services).DiscoverAsync();

        var centrala = await Catalog(services).SwitchAsync("centrala", on: true);

        Assert.Equal(("switch.centrala", true), Assert.Single(_switches.Sets));
        Assert.Equal(SwitchState.On, centrala.State);
    }

    [Fact]
    public async Task An_unknown_actuator_is_not_found_and_nothing_is_switched()
    {
        await using var services = await CreateAsync();

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => Catalog(services).SwitchAsync("attic-heater", on: true));
        await Assert.ThrowsAsync<NotFoundException>(() => Catalog(services).SetKindAsync("attic-heater", ActuatorKind.Boiler));

        Assert.Equal(Errors.Error.ActuatorNotFound.Code, ex.Code);
        Assert.Contains("attic-heater", ex.Message);
        Assert.Empty(_switches.Sets);
    }

    private static IActuatorCatalog Catalog(IServiceProvider services) => services.GetRequiredService<IActuatorCatalog>();

    private static Device Relay(string area, string entityId, string name) =>
        new($"device-{entityId}", name, "Tuya", "1 gang switch", area, [new DeviceEntity(entityId, name, "switch", null, null, "off")]);

    private Task<ServiceProvider> CreateAsync() => postgres.CreateAsync(_devices, _switches, _time);
}
