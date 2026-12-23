using Heating.Errors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

internal sealed class HeatingZones(
    IDbContextFactory<HomelabDbContext> dbFactory,
    TimeProvider time,
    ILogger<HeatingZones> logger) : IHeatingZones
{
    private static readonly DayOfWeek[] Week =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday,
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyList<ZoneInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var zones = await db.ZonesWithSchedule().AsNoTracking().OrderBy(z => z.Name).ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        return zones.Select(z => ToInfo(z, now)).ToList();
    }

    /// <inheritdoc />
    public async Task<ZoneInfo> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return ToInfo(await FindAsync(db, id, cancellationToken), time.GetUtcNow());
    }

    /// <inheritdoc />
    public async Task<ZoneInfo> CreateAsync(ZoneDefinition zone, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = new HeatingZone { Name = zone.Name };
        await ApplyAsync(db, row, zone, cancellationToken);
        db.HeatingZones.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        logger.ZoneAdded(row.Id, row.Name);
        return ToInfo(row, time.GetUtcNow());
    }

    /// <inheritdoc />
    public async Task<ZoneInfo> UpdateAsync(int id, ZoneDefinition zone, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await FindAsync(db, id, cancellationToken);
        await ApplyAsync(db, row, zone, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        logger.ZoneChanged(row.Id, row.Name);
        return ToInfo(row, time.GetUtcNow());
    }

    /// <inheritdoc />
    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.HeatingZones.Where(z => z.Id == id).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            Throw.ZoneNotFound(id);
        }

        logger.ZoneDeleted(id);
    }

    /// <inheritdoc />
    public async Task<ZoneInfo> SetProgramAsync(int id, IReadOnlyList<SwitchPointInfo> program, CancellationToken cancellationToken = default)
    {
        CheckProgram(program);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await FindAsync(db, id, cancellationToken);
        row.SwitchPoints.Clear();
        row.SwitchPoints.AddRange(program.Select(ToRow));
        await db.SaveChangesAsync(cancellationToken);

        logger.ZoneProgramSet(row.Id, row.Name, program.Count);
        return ToInfo(row, time.GetUtcNow());
    }

    /// <inheritdoc />
    public Task<ZoneInfo> HoldAsync(int id, HoldRequest hold, CancellationToken cancellationToken = default)
    {
        HeatingQueries.CheckTemperature(hold.Temperature, "A hold");
        if (hold.Until <= time.GetUtcNow())
        {
            Throw.HoldInThePast();
        }

        return SetOverrideAsync(id, HeatingOverrideKind.Hold, hold.Temperature, hold.Until.ToUniversalTime(), cancellationToken);
    }

    /// <inheritdoc />
    public Task<ZoneInfo> BoostAsync(int id, BoostRequest boost, CancellationToken cancellationToken = default) =>
        SetOverrideAsync(id, HeatingOverrideKind.Boost, null, time.GetUtcNow().AddMinutes(boost.Minutes), cancellationToken);

    /// <inheritdoc />
    public async Task<ZoneInfo> ClearOverrideAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await FindAsync(db, id, cancellationToken);
        if (row.Override is not null)
        {
            row.Override = null;
            await db.SaveChangesAsync(cancellationToken);
            logger.ZoneOverrideEnded(row.Id, row.Name);
        }

        return ToInfo(row, time.GetUtcNow());
    }

    /// <summary>Refuses a program with a point on no day, or two points at the same day and time.</summary>
    internal static void CheckProgram(IReadOnlyList<SwitchPointInfo> program)
    {
        if (program.Any(p => p.Days.Count == 0))
        {
            Throw.SwitchPointWithoutDays();
        }

        var clash = program
            .SelectMany(p => p.Days.Distinct(), (p, day) => (Day: day, p.Time))
            .GroupBy(x => x)
            .FirstOrDefault(g => g.Count() > 1);
        if (clash is not null)
        {
            Throw.SwitchPointClash(clash.Key.Day, clash.Key.Time);
        }
    }

    /// <summary>A zone's switching points as a program, ordered by time.</summary>
    internal static List<SwitchPointInfo> ToProgram(IEnumerable<HeatingSwitchPoint> points) =>
        points
            .OrderBy(p => p.Time)
            .Select(p => new SwitchPointInfo(Week.Where(d => p.Days.HasFlag(TargetResolver.ToWeekDays(d))).ToList(), p.Time, p.Level, p.Lead))
            .ToList();

    /// <summary>A program's point as a row.</summary>
    internal static HeatingSwitchPoint ToRow(SwitchPointInfo p) =>
        new()
        {
            Days = p.Days.Aggregate(WeekDays.None, (days, day) => days | TargetResolver.ToWeekDays(day)),
            Time = p.Time,
            Level = p.Level,
            Lead = p.Lead,
        };

    private static ZoneInfo ToInfo(HeatingZone z, DateTimeOffset now) =>
        new(
            z.Id,
            z.Name,
            z.MinimumTemperature,
            z.Sensors.Select(s => s.LogicalId).Order(StringComparer.Ordinal).ToList(),
            z.LevelTemperatures.ToDictionary(l => l.Level, l => l.Temperature),
            ToProgram(z.SwitchPoints),
            z.Override is { } o && o.Until > now ? new OverrideInfo(o.Kind, o.Temperature, o.Until) : null,
            z.Valves.Select(a => a.LogicalId).Order(StringComparer.Ordinal).ToList());

    private static async Task<HeatingZone> FindAsync(HomelabDbContext db, int id, CancellationToken cancellationToken) =>
        await db.ZonesWithSchedule().SingleOrDefaultAsync(z => z.Id == id, cancellationToken)
            ?? Throw.ZoneNotFound<HeatingZone>(id);

    /// <summary>Checks <paramref name="zone"/> and copies it onto <paramref name="row"/>.</summary>
    private static async Task ApplyAsync(HomelabDbContext db, HeatingZone row, ZoneDefinition zone, CancellationToken cancellationToken)
    {
        HeatingQueries.CheckTemperature(zone.MinimumTemperature, "The minimum temperature");
        var levels = zone.LevelTemperatures ?? new Dictionary<HeatingLevel, decimal>();
        foreach (var (level, temperature) in levels)
        {
            HeatingQueries.CheckTemperature(temperature, $"The {level} level");
        }

        var name = zone.Name.Trim();
        var lowerName = name.ToLowerInvariant();
        var taken = await db.HeatingZones
            .Where(z => z.Id != row.Id && z.Name.ToLower() == lowerName)
            .Select(z => z.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (taken is not null)
        {
            Throw.ZoneNameTaken(taken);
        }

        var sensorIds = (zone.SensorIds ?? []).Distinct(StringComparer.Ordinal).ToList();
        var sensors = await db.TemperatureSensors.Where(s => sensorIds.Contains(s.LogicalId)).ToListAsync(cancellationToken);
        var unknown = sensorIds.Except(sensors.Select(s => s.LogicalId), StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            Throw.UnknownSensors(unknown);
        }

        var valveIds = (zone.ValveIds ?? []).Distinct(StringComparer.Ordinal).ToList();
        var valves = await db.Actuators.Where(a => valveIds.Contains(a.LogicalId)).ToListAsync(cancellationToken);
        var unknownValves = valveIds.Except(valves.Select(a => a.LogicalId), StringComparer.Ordinal).ToList();
        if (unknownValves.Count > 0)
        {
            Throw.UnknownValves(unknownValves);
        }

        var boilerId = (await db.SettingsAsync(cancellationToken)).BoilerActuatorId;
        if (valves.FirstOrDefault(a => boilerId is null ? a.Kind == ActuatorKind.Boiler : a.LogicalId == boilerId) is { } boiler)
        {
            Throw.BoilerAsValve(boiler.LogicalId);
        }

        row.Name = name;
        row.MinimumTemperature = zone.MinimumTemperature;
        row.Sensors.Clear();
        row.Sensors.AddRange(sensors);
        row.Valves.Clear();
        row.Valves.AddRange(valves);

        // Updated in place: removing a level and adding it back under the same key would clash in the change tracker.
        row.LevelTemperatures.RemoveAll(l => !levels.ContainsKey(l.Level));
        foreach (var (level, temperature) in levels)
        {
            var existing = row.LevelTemperatures.FirstOrDefault(l => l.Level == level);
            if (existing is null)
            {
                row.LevelTemperatures.Add(new HeatingZoneLevel { Level = level, Temperature = temperature });
            }
            else
            {
                existing.Temperature = temperature;
            }
        }
    }

    private async Task<ZoneInfo> SetOverrideAsync(
        int id,
        HeatingOverrideKind kind,
        decimal? temperature,
        DateTimeOffset until,
        CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await FindAsync(db, id, cancellationToken);
        var now = time.GetUtcNow();
        row.Override ??= new HeatingOverride();
        row.Override.Kind = kind;
        row.Override.Temperature = temperature;
        row.Override.Until = until;
        row.Override.CreatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        logger.ZoneOverrideSet(
            row.Id,
            row.Name,
            kind,
            temperature,
            until);
        return ToInfo(row, now);
    }
}
