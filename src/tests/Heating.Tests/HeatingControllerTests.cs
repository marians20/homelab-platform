using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Persistence;
using Persistence.Entities;

namespace Heating.Tests;

public sealed class HeatingControllerTests : IClassFixture<PostgresFixture>
{
    private const string Relay = "switch.centrala";

    private static readonly DayOfWeek[] EveryDay = Enum.GetValues<DayOfWeek>();

    private readonly PostgresFixture _postgres;
    private readonly FakeTimeProvider _time = new();
    private readonly FakeSwitchController _switches = new();
    private readonly FakeSensorReader _sensors;

    public HeatingControllerTests(PostgresFixture postgres)
    {
        _postgres = postgres;
        _sensors = new FakeSensorReader(_time);
        _switches.States[Relay] = SwitchState.Off;
    }

    [Fact]
    public async Task A_cold_leading_zone_turns_the_boiler_on_and_the_run_is_saved()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        var zone = await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Readings["living-room"] = (20.2, null);

        await Controller(services).RunAsync();

        Assert.Equal((Relay, true), Assert.Single(_switches.Sets));
        var status = await Setup(services).GetStatusAsync();
        Assert.True(status.BoilerOn);
        Assert.Equal(_time.Now, status.LastSwitchedAt);
        Assert.Equal(_time.Now, status.EvaluatedAt);
        Assert.Equal("On: Living Room is 20.2 °C, heating to 21.0 °C", status.Reason);
        var saved = Assert.Single(status.Zones);
        Assert.Equal(
            new ZoneStatusInfo(zone, "Living Room", 20.2m, 16m, 21m, TargetSource.Program, HeatingLevel.Comfort, true, true, false, _time.Now, null),
            saved);
    }

    [Fact]
    public async Task The_boiler_keeps_heating_past_the_target_then_stops_once_the_minimum_on_time_is_over()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Readings["living-room"] = (20.5, null);
        await Controller(services).RunAsync();

        _time.Now = _time.Now.AddMinutes(1);
        _sensors.Readings["living-room"] = (21.1, null);
        await Controller(services).RunAsync();
        _time.Now = _time.Now.AddMinutes(1);
        _sensors.Readings["living-room"] = (21.3, null);
        await Controller(services).RunAsync();
        Assert.Equal([(Relay, true)], _switches.Sets);

        _time.Now = _time.Now.AddMinutes(3);
        await Controller(services).RunAsync();

        Assert.Equal([(Relay, true), (Relay, false)], _switches.Sets);
        Assert.False((await Setup(services).GetStatusAsync()).BoilerOn);
    }

    [Fact]
    public async Task While_heating_is_on_a_relay_switched_by_hand_is_set_back()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Readings["living-room"] = (22.0, null);
        _switches.States[Relay] = SwitchState.On;

        await Controller(services).RunAsync();

        Assert.Equal((Relay, false), Assert.Single(_switches.Sets));
    }

    [Fact]
    public async Task While_heating_is_off_the_relay_is_left_alone()
    {
        await using var services = await CreateAsync(enabled: false, "living-room");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Readings["living-room"] = (15.0, null);
        _switches.States[Relay] = SwitchState.On;

        await Controller(services).RunAsync();

        Assert.Empty(_switches.Sets);
        var status = await Setup(services).GetStatusAsync();
        Assert.False(status.BoilerOn);
        Assert.StartsWith("Heating is off", status.Reason);
        Assert.Equal(TargetSource.Off, Assert.Single(status.Zones).Source);
    }

    [Fact]
    public async Task While_heating_is_off_a_zone_below_the_frost_floor_is_heated_and_then_let_go()
    {
        await using var services = await CreateAsync(enabled: false, "garage");
        await ComfortZoneAsync(services, "Garage", ["garage"], lead: false);
        _sensors.Readings["garage"] = (4.5, null);

        await Controller(services).RunAsync();
        _time.Now = _time.Now.AddMinutes(10);
        _sensors.Readings["garage"] = (5.5, null);
        await Controller(services).RunAsync();
        _time.Now = _time.Now.AddMinutes(10);
        await Controller(services).RunAsync();

        Assert.Equal([(Relay, true), (Relay, false)], _switches.Sets);
        Assert.StartsWith("Heating is off", (await Setup(services).GetStatusAsync()).Reason);
    }

    [Fact]
    public async Task Without_a_boiler_nothing_is_switched_and_the_status_says_so()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Readings["living-room"] = (18.0, null);
        await using (var db = await Db(services))
        {
            await db.Actuators.ExecuteUpdateAsync(a => a.SetProperty(x => x.Kind, (ActuatorKind?)null));
        }

        await Controller(services).RunAsync();

        Assert.Empty(_switches.Sets);
        Assert.StartsWith("No boiler", (await Setup(services).GetStatusAsync()).Reason);
    }

    [Fact]
    public async Task A_zone_is_the_average_of_its_usable_sensors()
    {
        await using var services = await CreateAsync(enabled: true, "a", "b", "stale", "dead", "gone");
        await ComfortZoneAsync(services, "Living Room", ["a", "b", "stale", "dead", "gone"], lead: true);
        _sensors.Readings["a"] = (20.0, null);
        _sensors.Readings["b"] = (21.0, null);
        _sensors.Readings["stale"] = (5.0, _time.Now.AddMinutes(-241));
        _sensors.Readings["gone"] = (5.0, null);
        await using (var db = await Db(services))
        {
            await db.TemperatureSensors.Where(s => s.LogicalId == "gone").ExecuteUpdateAsync(s => s.SetProperty(x => x.Missing, true));
        }

        await Controller(services).RunAsync();

        Assert.Equal(20.5m, Assert.Single((await Setup(services).GetStatusAsync()).Zones).Temperature);
    }

    [Fact]
    public async Task When_home_assistant_cannot_be_read_nothing_is_switched_or_saved()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true);
        _sensors.Failure = new SensorReadException(SensorReadFailure.Transient, "HA-0009", "Home Assistant is down.");

        await Assert.ThrowsAsync<SensorReadException>(() => Controller(services).RunAsync());

        Assert.Empty(_switches.Sets);
        var status = await Setup(services).GetStatusAsync();
        Assert.Null(status.EvaluatedAt);
        Assert.Empty(status.Zones);
    }

    [Fact]
    public async Task A_zone_asking_for_heat_opens_its_valves_before_the_boiler_starts_and_the_other_valves_close()
    {
        await using var services = await CreateAsync(enabled: true, "living-room", "bedroom");
        await AddValvesAsync(services, "living-valve", "bedroom-valve");
        _switches.States["switch.bedroom_valve"] = SwitchState.On;
        var living = await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true, ["living-valve"]);
        var bedroom = await ComfortZoneAsync(services, "Bedroom", ["bedroom"], lead: true, ["bedroom-valve"]);
        _sensors.Readings["living-room"] = (20.2, null);
        _sensors.Readings["bedroom"] = (22.0, null);

        await Controller(services).RunAsync();

        Assert.Equal([("switch.living_valve", true), (Relay, true), ("switch.bedroom_valve", false)], _switches.Sets);
        var zones = (await Setup(services).GetStatusAsync()).Zones.ToDictionary(z => z.ZoneId);
        Assert.True(zones[living].ValvesOpen);
        Assert.False(zones[bedroom].ValvesOpen);
    }

    [Fact]
    public async Task A_valve_shared_by_two_zones_opens_when_either_asks()
    {
        await using var services = await CreateAsync(enabled: true, "bedroom", "bathroom");
        await AddValvesAsync(services, "upstairs-valve", "bathroom-valve");
        await ComfortZoneAsync(services, "Bedroom", ["bedroom"], lead: true, ["upstairs-valve"]);
        await ComfortZoneAsync(services, "Bathroom", ["bathroom"], lead: true, ["upstairs-valve", "bathroom-valve"]);
        _sensors.Readings["bedroom"] = (19.0, null);
        _sensors.Readings["bathroom"] = (22.0, null);

        await Controller(services).RunAsync();

        Assert.Equal([("switch.upstairs_valve", true), (Relay, true)], _switches.Sets);
        Assert.Equal(SwitchState.Off, _switches.States["switch.bathroom_valve"]);
    }

    [Fact]
    public async Task Once_the_zone_is_warm_its_valve_stays_open_while_the_boiler_runs_then_closes_after_it()
    {
        await using var services = await CreateAsync(enabled: true, "living-room");
        await AddValvesAsync(services, "living-valve");
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true, ["living-valve"]);
        _sensors.Readings["living-room"] = (20.0, null);
        await Controller(services).RunAsync();

        // Warm, but the boiler keeps its minimum on time: the valve stays open for the water to flow.
        _time.Now = _time.Now.AddMinutes(1);
        _sensors.Readings["living-room"] = (21.3, null);
        await Controller(services).RunAsync();
        Assert.Equal([("switch.living_valve", true), (Relay, true)], _switches.Sets);
        Assert.True(Assert.Single((await Setup(services).GetStatusAsync()).Zones).ValvesOpen);

        _time.Now = _time.Now.AddMinutes(4);
        await Controller(services).RunAsync();

        Assert.Equal([("switch.living_valve", true), (Relay, true), (Relay, false), ("switch.living_valve", false)], _switches.Sets);
        Assert.False(Assert.Single((await Setup(services).GetStatusAsync()).Zones).ValvesOpen);
    }

    [Fact]
    public async Task While_heating_is_off_the_valves_are_left_alone()
    {
        await using var services = await CreateAsync(enabled: false, "living-room");
        await AddValvesAsync(services, "living-valve");
        _switches.States["switch.living_valve"] = SwitchState.On;
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true, ["living-valve"]);
        _sensors.Readings["living-room"] = (15.0, null);

        await Controller(services).RunAsync();

        Assert.Empty(_switches.Sets);
        Assert.Null(Assert.Single((await Setup(services).GetStatusAsync()).Zones).ValvesOpen);
    }

    [Fact]
    public async Task While_heating_is_off_a_zone_below_the_frost_floor_gets_its_valve_opened()
    {
        await using var services = await CreateAsync(enabled: false, "garage", "living-room");
        await AddValvesAsync(services, "garage-valve", "living-valve");
        _switches.States["switch.living_valve"] = SwitchState.On;
        await ComfortZoneAsync(services, "Garage", ["garage"], lead: false, ["garage-valve"]);
        await ComfortZoneAsync(services, "Living Room", ["living-room"], lead: true, ["living-valve"]);
        _sensors.Readings["garage"] = (4.5, null);
        _sensors.Readings["living-room"] = (15.0, null);

        await Controller(services).RunAsync();

        Assert.Equal([("switch.garage_valve", true), (Relay, true), ("switch.living_valve", false)], _switches.Sets);
    }

    private static IHeatingSetup Setup(IServiceProvider services) => services.GetRequiredService<IHeatingSetup>();

    private static Task<HomelabDbContext> Db(IServiceProvider services) =>
        services.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();

    /// <summary>A zone at Comfort (21 °C) all week.</summary>
    private static async Task<int> ComfortZoneAsync(IServiceProvider services, string name, string[] sensorIds, bool lead, string[]? valveIds = null)
    {
        var zones = services.GetRequiredService<IHeatingZones>();
        var zone = await zones.CreateAsync(new ZoneDefinition(name, SensorIds: sensorIds, ValveIds: valveIds));
        await zones.SetProgramAsync(zone.Id, [new(EveryDay, new TimeOnly(0, 0), HeatingLevel.Comfort, lead)]);
        return zone.Id;
    }

    /// <summary>Adds valve actuators, closed: <c>living-valve</c> is <c>switch.living_valve</c>.</summary>
    private async Task AddValvesAsync(IServiceProvider services, params string[] ids)
    {
        await PostgresFixture.AddValvesAsync(services, ids);
        foreach (var id in ids)
        {
            _switches.States[PostgresFixture.ValveEntityId(id)] = SwitchState.Off;
        }
    }

    private HeatingController Controller(IServiceProvider services) =>
        new(
            services.GetRequiredService<IDbContextFactory<HomelabDbContext>>(),
            _sensors,
            _switches,
            _time,
            NullLogger<HeatingController>.Instance);

    private async Task<ServiceProvider> CreateAsync(bool enabled, params string[] sensorIds)
    {
        var services = await _postgres.CreateAsync(_time, sensorIds);
        var setup = Setup(services);
        await setup.UpdateSettingsAsync((await setup.GetSettingsAsync()) with { Enabled = enabled });
        return services;
    }
}
