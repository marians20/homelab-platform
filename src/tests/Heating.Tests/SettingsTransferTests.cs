using ErrorReporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Persistence.Entities;

namespace Heating.Tests;

public sealed class SettingsTransferTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task An_export_imported_over_a_different_configuration_brings_it_back_but_keeps_the_heating_switch()
    {
        await using var services = await postgres.CreateAsync(_time, "living-room-temperature", "bedroom-temperature");
        var original = await ConfigureAsync(services);
        var transfer = Transfer(services);
        var exported = await transfer.ExportAsync();

        // The other machine: heating on, other levels, a zone more, one less, a hold, a sensor off, no boiler kind.
        var setup = services.GetRequiredService<IHeatingSetup>();
        var zones = services.GetRequiredService<IHeatingZones>();
        await setup.UpdateSettingsAsync((await setup.GetSettingsAsync()) with { Enabled = true, FrostFloor = 8m });
        await setup.SetLevelsAsync(new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 23m });
        await zones.DeleteAsync(original.Bedroom.Id);
        await zones.CreateAsync(new ZoneDefinition("Garage"));
        await zones.HoldAsync(original.Living.Id, new HoldRequest(25m, _time.Now.AddHours(2)));
        await using (var db = await Db(services))
        {
            db.TemperatureSensors.Single(s => s.LogicalId == "bedroom-temperature").Enabled = true;
            db.Actuators.Single(a => a.LogicalId == "centrala").Kind = null;
            await db.SaveChangesAsync();
        }

        var result = await transfer.ImportAsync(exported);
        var again = await transfer.ExportAsync();

        Assert.Equal(new SettingsImportResult(2, 2, 2, 3, []), result with { Warnings = [] });
        Assert.Empty(result.Warnings);
        Assert.Equal(["bedroom-valve", "upstairs-valve"], again.Zones.Single(z => z.Name == "Bedroom").ValveIds);
        Assert.True(again.Heating.Enabled);
        Assert.Equivalent(exported with { Heating = exported.Heating with { Enabled = true } }, again, strict: true);
        Assert.All(await zones.ListAsync(), z => Assert.Null(z.Override));
    }

    [Fact]
    public async Task Sensors_and_actuators_this_machine_does_not_have_are_skipped_with_a_warning()
    {
        await using var services = await postgres.CreateAsync(_time, "living-room-temperature");
        var transfer = Transfer(services);
        var file = await transfer.ExportAsync();
        file = file with
        {
            Heating = file.Heating with { BoilerActuatorId = "old-boiler" },
            Zones = [new ZoneSettings("Attic", 16m, ["living-room-temperature", "attic-temperature"], new Dictionary<HeatingLevel, decimal>(), [], ["attic-valve", "centrala"])],
            Sensors = [.. file.Sensors, new SensorSettings("attic-temperature", "Attic", true)],
            Actuators = [.. file.Actuators, new ActuatorSettings("old-boiler", "Old boiler", ActuatorKind.Boiler)],
        };

        var result = await transfer.ImportAsync(file);

        Assert.Equal(
            [
                "The boiler actuator 'old-boiler' is not here: the actuator of kind Boiler is used instead.",
                "The sensor 'attic-temperature' is not here: it was skipped.",
                "The actuator 'old-boiler' is not here: it was skipped.",
                "The sensor 'attic-temperature' of 'Attic' is not here: the zone was imported without it.",
                "The valve 'attic-valve' of 'Attic' is not here: the zone was imported without it.",
                "The valve 'centrala' of 'Attic' is the boiler here: the zone was imported without it.",
            ],
            result.Warnings);
        var attic = Assert.Single(await services.GetRequiredService<IHeatingZones>().ListAsync());
        Assert.Equal(["living-room-temperature"], attic.SensorIds);
        Assert.Empty(attic.ValveIds);
        Assert.Null((await services.GetRequiredService<IHeatingSetup>().GetSettingsAsync()).BoilerActuatorId);
    }

    [Fact]
    public async Task A_file_that_does_not_make_sense_changes_nothing()
    {
        await using var services = await postgres.CreateAsync(_time, "living-room-temperature", "bedroom-temperature");
        await ConfigureAsync(services);
        var transfer = Transfer(services);
        var before = await transfer.ExportAsync();
        var start = _time.Now;
        var clash = new SwitchPointInfo([DayOfWeek.Monday], new TimeOnly(7, 0), HeatingLevel.Eco, false);

        SettingsFile[] bad =
        [
            before with { Version = 2 },
            before with { Heating = before.Heating with { TimeZone = "Mars/Olympus" } },
            before with { Levels = new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 45m } },
            before with { Zones = [.. before.Zones, before.Zones[0] with { Name = "living room " }] },
            before with { Zones = [before.Zones[0] with { Program = [clash, clash] }, before.Zones[1]] },
            before with { Holidays = [new HolidaySettings("Backwards", start, start, HeatingLevel.Eco, 0, null)] },
            before with { Holidays = [new HolidaySettings("Nowhere", start, start.AddDays(1), HeatingLevel.Eco, 0, "Garage")] },
        ];

        foreach (var file in bad)
        {
            await Assert.ThrowsAsync<ValidationException>(() => transfer.ImportAsync(file));
        }

        Assert.Equivalent(before with { ExportedAt = default }, (await transfer.ExportAsync()) with { ExportedAt = default }, strict: true);
    }

    private static Task<HomelabDbContext> Db(IServiceProvider services) =>
        services.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();

    private static ISettingsTransfer Transfer(IServiceProvider services) => services.GetRequiredService<ISettingsTransfer>();

    /// <summary>Two zones with programs, own levels and sensors, a holiday for one and one for all, a sensor off.</summary>
    private async Task<(ZoneInfo Living, ZoneInfo Bedroom)> ConfigureAsync(IServiceProvider services)
    {
        var setup = services.GetRequiredService<IHeatingSetup>();
        var zones = services.GetRequiredService<IHeatingZones>();
        var holidays = services.GetRequiredService<IHeatingHolidays>();
        await setup.UpdateSettingsAsync((await setup.GetSettingsAsync()) with { BoilerActuatorId = "centrala", TurnOnBelow = 0.4m });
        await setup.SetLevelsAsync(new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 21.5m, [HeatingLevel.Night] = 16.5m });
        await PostgresFixture.AddValvesAsync(services, "upstairs-valve", "bedroom-valve");
        var living = await zones.CreateAsync(new ZoneDefinition("Living Room", 17m, ["living-room-temperature"], ValveIds: ["upstairs-valve"]));
        var bedroom = await zones.CreateAsync(new ZoneDefinition(
            "Bedroom",
            15m,
            ["bedroom-temperature"],
            new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Night] = 18m },
            ["upstairs-valve", "bedroom-valve"]));
        await zones.SetProgramAsync(living.Id, [new(Weekdays, new TimeOnly(6, 30), HeatingLevel.Comfort, true), new(Weekdays, new TimeOnly(22, 0), HeatingLevel.Night, false)]);
        await zones.SetProgramAsync(bedroom.Id, [new([DayOfWeek.Saturday, DayOfWeek.Sunday], new TimeOnly(8, 0), HeatingLevel.Comfort, true)]);
        await holidays.CreateAsync(new HolidayDefinition("Ski trip", _time.Now.AddDays(30), _time.Now.AddDays(37), HeatingLevel.Frost));
        await holidays.CreateAsync(new HolidayDefinition("Guests", _time.Now.AddDays(10), _time.Now.AddDays(12), HeatingLevel.Comfort, 1, bedroom.Id));
        await using var db = await Db(services);
        db.TemperatureSensors.Single(s => s.LogicalId == "bedroom-temperature").Enabled = false;
        await db.SaveChangesAsync();
        return (living, bedroom);
    }
}
