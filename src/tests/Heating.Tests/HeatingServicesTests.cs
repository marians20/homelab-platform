using ErrorReporting;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Entities;

namespace Heating.Tests;

public sealed class HeatingServicesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void The_migration_seeds_the_agreed_defaults_with_heating_off()
    {
        var settings = postgres.SeededSettings;
        var levels = postgres.SeededLevels;

        Assert.Equal(
            new HeatingSettingsInfo(false, null, "Europe/Bucharest", 5m, 0.3m, 0.2m, 5, 5, 0.5m, 1.5m, 240, 240),
            settings);
        Assert.Equal(21m, levels[HeatingLevel.Comfort]);
        Assert.Equal(18m, levels[HeatingLevel.Eco]);
        Assert.Equal(17m, levels[HeatingLevel.Night]);
        Assert.Equal(7m, levels[HeatingLevel.Frost]);
    }

    [Fact]
    public async Task Settings_are_saved_and_an_unknown_time_zone_or_boiler_is_refused()
    {
        await using var services = await CreateAsync();
        var setup = Setup(services);
        var settings = await setup.GetSettingsAsync();

        var saved = await setup.UpdateSettingsAsync(settings with { BoilerActuatorId = "centrala", TurnOnBelow = 0.5m, MinimumOnMinutes = 8 });

        Assert.Equal(saved, await setup.GetSettingsAsync());
        Assert.Equal("centrala", saved.BoilerActuatorId);
        await Assert.ThrowsAsync<ValidationException>(() => setup.UpdateSettingsAsync(settings with { TimeZone = "Mars/Olympus" }));
        await Assert.ThrowsAsync<ValidationException>(() => setup.UpdateSettingsAsync(settings with { BoilerActuatorId = "attic" }));
    }

    [Fact]
    public async Task SetLevelsAsync_changes_only_the_levels_sent_and_refuses_silly_temperatures()
    {
        await using var services = await CreateAsync();
        var setup = Setup(services);

        var levels = await setup.SetLevelsAsync(new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 21.5m });

        Assert.Equal(21.5m, levels[HeatingLevel.Comfort]);
        Assert.Equal(18m, levels[HeatingLevel.Eco]);
        await Assert.ThrowsAsync<ValidationException>(() =>
            setup.SetLevelsAsync(new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Eco] = 45m }));
    }

    [Fact]
    public async Task A_zone_is_created_with_its_sensors_and_can_be_changed()
    {
        await using var services = await CreateAsync("living-room-temperature", "bedroom-temperature");
        var zones = Zones(services);

        var created = await zones.CreateAsync(new ZoneDefinition(" Living Room ", SensorIds: ["living-room-temperature"]));
        var changed = await zones.UpdateAsync(
            created.Id,
            new ZoneDefinition(
                "Living Room",
                17m,
                ["living-room-temperature", "bedroom-temperature"],
                new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 20.5m }));
        var again = await zones.UpdateAsync(
            created.Id,
            new ZoneDefinition("Living Room", 17m, ["bedroom-temperature"], new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 20m }));

        Assert.Equal("Living Room", created.Name);
        Assert.Equal(16m, created.MinimumTemperature);
        Assert.Equal(["living-room-temperature"], created.SensorIds);
        Assert.Equal(["bedroom-temperature", "living-room-temperature"], changed.SensorIds);
        Assert.Equal(20.5m, changed.LevelTemperatures[HeatingLevel.Comfort]);
        Assert.Equivalent(again, await zones.GetAsync(created.Id), strict: true);
        Assert.Equal(20m, again.LevelTemperatures[HeatingLevel.Comfort]);
    }

    [Fact]
    public async Task A_zone_with_a_taken_name_or_an_unknown_sensor_is_refused()
    {
        await using var services = await CreateAsync("office-temperature");
        var zones = Zones(services);
        await zones.CreateAsync(new ZoneDefinition("Office"));

        var taken = await Assert.ThrowsAsync<ValidationException>(() => zones.CreateAsync(new ZoneDefinition("office")));
        var unknown = await Assert.ThrowsAsync<ValidationException>(() =>
            zones.CreateAsync(new ZoneDefinition("Bedroom", SensorIds: ["office-temperature", "attic-temperature"])));

        Assert.Equal(Heating.Errors.Error.ZoneNameTaken.Code, taken.Code);
        Assert.Contains("Office", taken.Message);
        Assert.Equal(Heating.Errors.Error.UnknownSensors.Code, unknown.Code);
        Assert.Contains("attic-temperature", unknown.Message);
        Assert.Single(await zones.ListAsync());
    }

    [Fact]
    public async Task Zones_get_valves_and_may_share_them()
    {
        await using var services = await CreateAsync();
        await PostgresFixture.AddValvesAsync(services, "upstairs-valve", "bathroom-valve");
        var zones = Zones(services);

        var bedroom = await zones.CreateAsync(new ZoneDefinition("Bedroom", ValveIds: ["upstairs-valve"]));
        var bathroom = await zones.CreateAsync(new ZoneDefinition("Bathroom", ValveIds: ["upstairs-valve", "bathroom-valve", "upstairs-valve"]));
        var changed = await zones.UpdateAsync(bedroom.Id, new ZoneDefinition("Bedroom", ValveIds: []));

        Assert.Equal(["upstairs-valve"], bedroom.ValveIds);
        Assert.Equal(["bathroom-valve", "upstairs-valve"], bathroom.ValveIds);
        Assert.Equivalent(bathroom, await zones.GetAsync(bathroom.Id), strict: true);
        Assert.Empty(changed.ValveIds);
    }

    [Fact]
    public async Task An_unknown_valve_or_the_boiler_as_a_valve_is_refused()
    {
        await using var services = await CreateAsync();
        var zones = Zones(services);

        var unknown = await Assert.ThrowsAsync<ValidationException>(() => zones.CreateAsync(new ZoneDefinition("Office", ValveIds: ["attic-valve"])));
        var boiler = await Assert.ThrowsAsync<ValidationException>(() => zones.CreateAsync(new ZoneDefinition("Office", ValveIds: ["centrala"])));

        Assert.Equal(Heating.Errors.Error.UnknownValves.Code, unknown.Code);
        Assert.Contains("attic-valve", unknown.Message);
        Assert.Equal(Heating.Errors.Error.BoilerAsValve.Code, boiler.Code);
        Assert.Empty(await zones.ListAsync());
    }

    [Fact]
    public async Task SetProgramAsync_replaces_the_program_and_refuses_two_points_at_the_same_time()
    {
        await using var services = await CreateAsync();
        var zones = Zones(services);
        var zone = await zones.CreateAsync(new ZoneDefinition("Bedroom"));
        await zones.SetProgramAsync(zone.Id, [new([DayOfWeek.Sunday], new TimeOnly(9, 0), HeatingLevel.Comfort, true)]);

        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var saved = await zones.SetProgramAsync(
            zone.Id,
            [
                new(weekdays, new TimeOnly(22, 0), HeatingLevel.Night, true),
                new(weekdays, new TimeOnly(6, 30), HeatingLevel.Comfort, true),
            ]);

        Assert.Equal([new TimeOnly(6, 30), new TimeOnly(22, 0)], saved.Program.Select(p => p.Time));
        Assert.Equal(weekdays, saved.Program[0].Days);
        await Assert.ThrowsAsync<ValidationException>(() => zones.SetProgramAsync(
            zone.Id,
            [
                new([DayOfWeek.Monday, DayOfWeek.Saturday], new TimeOnly(7, 0), HeatingLevel.Comfort, true),
                new([DayOfWeek.Saturday], new TimeOnly(7, 0), HeatingLevel.Eco, false),
            ]));
        await Assert.ThrowsAsync<ValidationException>(() =>
            zones.SetProgramAsync(zone.Id, [new([], new TimeOnly(7, 0), HeatingLevel.Comfort, true)]));
        Assert.Equal(2, (await zones.GetAsync(zone.Id)).Program.Count);
    }

    [Fact]
    public async Task A_hold_and_a_boost_replace_each_other_end_on_time_and_can_be_cleared()
    {
        await using var services = await CreateAsync();
        var zones = Zones(services);
        var zone = await zones.CreateAsync(new ZoneDefinition("Office"));

        var held = await zones.HoldAsync(zone.Id, new HoldRequest(22m, _time.Now.AddHours(2).ToOffset(TimeSpan.FromHours(2))));
        var boosted = await zones.BoostAsync(zone.Id, new BoostRequest(45));

        Assert.Equal(new OverrideInfo(HeatingOverrideKind.Hold, 22m, _time.Now.AddHours(2)), held.Override);
        Assert.Equal(new OverrideInfo(HeatingOverrideKind.Boost, null, _time.Now.AddMinutes(45)), boosted.Override);

        _time.Now = _time.Now.AddMinutes(45);
        Assert.Null((await zones.GetAsync(zone.Id)).Override);

        await zones.BoostAsync(zone.Id, new BoostRequest(30));
        Assert.Null((await zones.ClearOverrideAsync(zone.Id)).Override);
        await Assert.ThrowsAsync<ValidationException>(() => zones.HoldAsync(zone.Id, new HoldRequest(22m, _time.Now)));
    }

    [Fact]
    public async Task An_unknown_zone_is_not_found()
    {
        await using var services = await CreateAsync();
        var zones = Zones(services);

        await Assert.ThrowsAsync<NotFoundException>(() => zones.GetAsync(404));
        await Assert.ThrowsAsync<NotFoundException>(() => zones.DeleteAsync(404));
        await Assert.ThrowsAsync<NotFoundException>(() => zones.BoostAsync(404, new BoostRequest()));
        await Assert.ThrowsAsync<NotFoundException>(() => zones.SetProgramAsync(404, []));
    }

    [Fact]
    public async Task Deleting_a_zone_takes_its_own_holidays_and_keeps_the_ones_for_every_zone()
    {
        await using var services = await CreateAsync("office-temperature");
        var zones = Zones(services);
        var holidays = Holidays(services);
        var zone = await zones.CreateAsync(new ZoneDefinition("Office", SensorIds: ["office-temperature"]));
        await zones.SetProgramAsync(zone.Id, [new([DayOfWeek.Monday], new TimeOnly(7, 0), HeatingLevel.Comfort, true)]);
        await zones.BoostAsync(zone.Id, new BoostRequest());
        await holidays.CreateAsync(new HolidayDefinition("Office closed", _time.Now, _time.Now.AddDays(3), HeatingLevel.Frost, ZoneId: zone.Id));
        var everywhere = await holidays.CreateAsync(new HolidayDefinition("Away", _time.Now, _time.Now.AddDays(3), HeatingLevel.Eco));

        await zones.DeleteAsync(zone.Id);

        Assert.Empty(await zones.ListAsync());
        Assert.Equal([everywhere], await holidays.ListAsync());
    }

    [Fact]
    public async Task Holidays_are_saved_in_utc_listed_until_they_end_and_checked()
    {
        await using var services = await CreateAsync();
        var holidays = Holidays(services);
        var bucharest = TimeSpan.FromHours(2);
        var start = new DateTimeOffset(2026, 12, 24, 18, 0, 0, bucharest);

        var created = await holidays.CreateAsync(new HolidayDefinition("Christmas", start, start.AddDays(3), HeatingLevel.Eco, Priority: 1));
        var past = await holidays.CreateAsync(new HolidayDefinition("Past", _time.Now.AddDays(-2), _time.Now, HeatingLevel.Frost));
        var changed = await holidays.UpdateAsync(created.Id, new HolidayDefinition("Christmas", start, start.AddDays(4), HeatingLevel.Frost));

        Assert.Equal(TimeSpan.Zero, created.Start.Offset);
        Assert.Equal(start, created.Start);
        Assert.Equal([changed], await holidays.ListAsync());
        Assert.Equal(HeatingLevel.Frost, changed.Level);
        await Assert.ThrowsAsync<ValidationException>(() =>
            holidays.CreateAsync(new HolidayDefinition("Backwards", start, start, HeatingLevel.Eco)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            holidays.CreateAsync(new HolidayDefinition("Nowhere", start, start.AddDays(1), HeatingLevel.Eco, ZoneId: 404)));
        await holidays.DeleteAsync(past.Id);
        await Assert.ThrowsAsync<NotFoundException>(() => holidays.DeleteAsync(past.Id));
    }

    [Fact]
    public async Task GetTargetsAsync_works_out_every_zone_from_what_is_stored()
    {
        await using var services = await CreateAsync();
        var setup = Setup(services);
        await setup.UpdateSettingsAsync((await setup.GetSettingsAsync()) with { Enabled = true });
        var zones = Zones(services);
        var living = await zones.CreateAsync(new ZoneDefinition("Living Room"));
        var bedroom = await zones.CreateAsync(new ZoneDefinition("Bedroom", 15m));
        var office = await zones.CreateAsync(new ZoneDefinition("Office"));
        var everyDay = Enum.GetValues<DayOfWeek>();
        await zones.SetProgramAsync(living.Id, [new(everyDay, new TimeOnly(6, 0), HeatingLevel.Comfort, true)]);
        await zones.SetProgramAsync(bedroom.Id, [new(everyDay, new TimeOnly(6, 0), HeatingLevel.Comfort, false)]);
        await zones.HoldAsync(office.Id, new HoldRequest(19m, _time.Now.AddHours(1)));
        await Holidays(services).CreateAsync(new HolidayDefinition("Bedroom aired", _time.Now.AddHours(-1), _time.Now.AddHours(1), HeatingLevel.Frost, ZoneId: bedroom.Id));

        var targets = (await setup.GetTargetsAsync()).ToDictionary(t => t.Name, t => t);

        Assert.Equal(["Bedroom", "Living Room", "Office"], targets.Keys);
        Assert.Equal((7m, TargetSource.Holiday), (targets["Bedroom"].Target.Temperature, targets["Bedroom"].Target.Source));
        Assert.Equal(15m, targets["Bedroom"].MinimumTemperature);
        Assert.Equal((21m, TargetSource.Program, true), (targets["Living Room"].Target.Temperature, targets["Living Room"].Target.Source, targets["Living Room"].Target.Lead));
        Assert.Equal((19m, TargetSource.Hold), (targets["Office"].Target.Temperature, targets["Office"].Target.Source));
    }

    private static IHeatingSetup Setup(IServiceProvider services) => services.GetRequiredService<IHeatingSetup>();

    private static IHeatingZones Zones(IServiceProvider services) => services.GetRequiredService<IHeatingZones>();

    private static IHeatingHolidays Holidays(IServiceProvider services) => services.GetRequiredService<IHeatingHolidays>();

    private Task<ServiceProvider> CreateAsync(params string[] sensorIds) => postgres.CreateAsync(_time, sensorIds);
}
