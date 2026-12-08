using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

internal sealed class SettingsTransfer(
    IDbContextFactory<HomelabDbContext> dbFactory,
    TimeProvider time,
    ILogger<SettingsTransfer> logger) : ISettingsTransfer
{
    /// <inheritdoc />
    public async Task<SettingsFile> ExportAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await db.SettingsAsync(cancellationToken);
        var zones = await db.ZonesWithSchedule().AsNoTracking().OrderBy(z => z.Name).ToListAsync(cancellationToken);
        var zoneNames = zones.ToDictionary(z => z.Id, z => z.Name);
        var holidays = await db.HeatingHolidays.AsNoTracking().OrderBy(h => h.Start).ThenBy(h => h.Id).ToListAsync(cancellationToken);
        var sensors = await db.TemperatureSensors.AsNoTracking().OrderBy(s => s.LogicalId).ToListAsync(cancellationToken);
        var actuators = await db.Actuators.AsNoTracking().OrderBy(a => a.LogicalId).ToListAsync(cancellationToken);

        return new SettingsFile(
            SettingsFile.CurrentVersion,
            time.GetUtcNow(),
            new HeatingSettingsInfo(
                settings.Enabled,
                settings.BoilerActuatorId,
                settings.TimeZone,
                settings.FrostFloor,
                settings.TurnOnBelow,
                settings.TurnOffAbove,
                settings.MinimumOnMinutes,
                settings.MinimumOffMinutes,
                settings.GuardMargin,
                settings.LeadCeiling,
                settings.MaximumRunMinutes,
                settings.StaleAfterMinutes),
            await db.LevelsAsync(cancellationToken),
            zones
                .Select(z => new ZoneSettings(
                    z.Name,
                    z.MinimumTemperature,
                    z.Sensors.Select(s => s.LogicalId).Order(StringComparer.Ordinal).ToList(),
                    z.LevelTemperatures.ToDictionary(l => l.Level, l => l.Temperature),
                    HeatingZones.ToProgram(z.SwitchPoints)))
                .ToList(),
            holidays
                .Select(h => new HolidaySettings(h.Name, h.Start, h.End, h.Level, h.Priority, h.ZoneId is { } id ? zoneNames[id] : null))
                .ToList(),
            sensors.Select(s => new SensorSettings(s.LogicalId, s.Name, s.Enabled)).ToList(),
            actuators.Select(a => new ActuatorSettings(a.LogicalId, a.Name, a.Kind)).ToList());
    }

    /// <inheritdoc />
    public async Task<SettingsImportResult> ImportAsync(SettingsFile file, CancellationToken cancellationToken = default)
    {
        Check(file);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // With retries on, a transaction of our own has to run inside the execution strategy.
        var result = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var imported = await ReplaceAsync(db, file, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return imported;
        });

        logger.LogInformation(
            "Settings imported from a file exported at {ExportedAt}: {Zones} zones, {Holidays} holidays, {Sensors} sensors, {Actuators} actuators, warnings {@Warnings}",
            file.ExportedAt,
            result.Zones,
            result.Holidays,
            result.Sensors,
            result.Actuators,
            result.Warnings);
        return result;
    }

    /// <summary>Refuses a file the heating services would refuse piece by piece.</summary>
    private static void Check(SettingsFile file)
    {
        if (file.Version != SettingsFile.CurrentVersion)
        {
            throw new HeatingValidationException($"This is a version {file.Version} file; only version {SettingsFile.CurrentVersion} can be imported.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(file.Heating.TimeZone, out _))
        {
            throw new HeatingValidationException($"'{file.Heating.TimeZone}' is not a known time zone.");
        }

        foreach (var (level, temperature) in file.Levels)
        {
            HeatingQueries.CheckTemperature(temperature, $"The {level} level");
        }

        var duplicate = file.Zones.GroupBy(z => z.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new HeatingValidationException($"There are two zones named '{duplicate.Key}'.");
        }

        foreach (var zone in file.Zones)
        {
            HeatingQueries.CheckTemperature(zone.MinimumTemperature, $"The minimum temperature of '{zone.Name}'");
            foreach (var (level, temperature) in zone.LevelTemperatures)
            {
                HeatingQueries.CheckTemperature(temperature, $"The {level} level of '{zone.Name}'");
            }

            try
            {
                HeatingZones.CheckProgram(zone.Program);
            }
            catch (HeatingValidationException e)
            {
                throw new HeatingValidationException($"'{zone.Name}': {e.Message}");
            }
        }

        var zoneNames = file.Zones.Select(z => z.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var holiday in file.Holidays)
        {
            if (holiday.End <= holiday.Start)
            {
                throw new HeatingValidationException($"The holiday '{holiday.Name}' ends before it starts.");
            }

            if (holiday.Zone is { } zone && !zoneNames.Contains(zone.Trim()))
            {
                throw new HeatingValidationException($"The holiday '{holiday.Name}' is for the zone '{zone}', which is not in the file.");
            }
        }
    }

    private static async Task<SettingsImportResult> ReplaceAsync(HomelabDbContext db, SettingsFile file, CancellationToken cancellationToken)
    {
        var warnings = new List<string>();
        var sensors = await db.TemperatureSensors.ToDictionaryAsync(s => s.LogicalId, StringComparer.Ordinal, cancellationToken);
        var actuators = await db.Actuators.ToDictionaryAsync(a => a.LogicalId, StringComparer.Ordinal, cancellationToken);

        // Everything but the on/off switch, which stays as it is here.
        var settings = await db.SettingsAsync(cancellationToken);
        var heating = file.Heating;
        if (heating.BoilerActuatorId is { } boiler && !actuators.ContainsKey(boiler))
        {
            warnings.Add($"The boiler actuator '{boiler}' is not here: the actuator of kind Boiler is used instead.");
        }

        settings.BoilerActuatorId = heating.BoilerActuatorId is { } id && actuators.ContainsKey(id) ? id : null;
        settings.TimeZone = heating.TimeZone;
        settings.FrostFloor = heating.FrostFloor;
        settings.TurnOnBelow = heating.TurnOnBelow;
        settings.TurnOffAbove = heating.TurnOffAbove;
        settings.MinimumOnMinutes = heating.MinimumOnMinutes;
        settings.MinimumOffMinutes = heating.MinimumOffMinutes;
        settings.GuardMargin = heating.GuardMargin;
        settings.LeadCeiling = heating.LeadCeiling;
        settings.MaximumRunMinutes = heating.MaximumRunMinutes;
        settings.StaleAfterMinutes = heating.StaleAfterMinutes;

        foreach (var row in await db.HeatingLevels.ToListAsync(cancellationToken))
        {
            if (file.Levels.TryGetValue(row.Level, out var temperature))
            {
                row.Temperature = temperature;
            }
        }

        var sensorsSet = 0;
        foreach (var sensor in file.Sensors)
        {
            if (sensors.TryGetValue(sensor.Id, out var row))
            {
                row.Enabled = sensor.Enabled;
                sensorsSet++;
            }
            else
            {
                warnings.Add($"The sensor '{sensor.Id}' is not here: it was skipped.");
            }
        }

        var actuatorsSet = 0;
        foreach (var actuator in file.Actuators)
        {
            if (actuators.TryGetValue(actuator.Id, out var row))
            {
                row.Kind = actuator.Kind;
                actuatorsSet++;
            }
            else
            {
                warnings.Add($"The actuator '{actuator.Id}' is not here: it was skipped.");
            }
        }

        // Zones go with their sensors' links, levels, programs, holds, boosts, holidays and last status.
        await db.HeatingHolidays.ExecuteDeleteAsync(cancellationToken);
        await db.HeatingZones.ExecuteDeleteAsync(cancellationToken);

        var zones = file.Zones
            .Select(z => new HeatingZone
            {
                Name = z.Name.Trim(),
                MinimumTemperature = z.MinimumTemperature,
                Sensors = z.SensorIds
                    .Distinct(StringComparer.Ordinal)
                    .Where(s => sensors.ContainsKey(s))
                    .Select(s => sensors[s])
                    .ToList(),
                LevelTemperatures = z.LevelTemperatures.Select(l => new HeatingZoneLevel { Level = l.Key, Temperature = l.Value }).ToList(),
                SwitchPoints = z.Program.Select(HeatingZones.ToRow).ToList(),
            })
            .ToList();
        db.HeatingZones.AddRange(zones);
        warnings.AddRange(file.Zones.SelectMany(z => z.SensorIds
            .Where(s => !sensors.ContainsKey(s))
            .Select(s => $"The sensor '{s}' of '{z.Name.Trim()}' is not here: the zone was imported without it.")));
        await db.SaveChangesAsync(cancellationToken);

        var zoneIds = zones.ToDictionary(z => z.Name, z => z.Id, StringComparer.OrdinalIgnoreCase);
        db.HeatingHolidays.AddRange(file.Holidays.Select(h => new HeatingHoliday
        {
            Name = h.Name.Trim(),
            Start = h.Start.ToUniversalTime(),
            End = h.End.ToUniversalTime(),
            Level = h.Level,
            Priority = h.Priority,
            ZoneId = h.Zone is { } zone ? zoneIds[zone.Trim()] : null,
        }));
        await db.SaveChangesAsync(cancellationToken);

        return new SettingsImportResult(zones.Count, file.Holidays.Count, sensorsSet, actuatorsSet, warnings);
    }
}
