using Heating.Errors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

internal sealed class HeatingSetup(
    IDbContextFactory<HomelabDbContext> dbFactory,
    TimeProvider time,
    ILogger<HeatingSetup> logger) : IHeatingSetup
{
    /// <inheritdoc />
    public async Task<HeatingSettingsInfo> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return ToInfo(await db.SettingsAsync(cancellationToken));
    }

    /// <inheritdoc />
    public async Task<HeatingSettingsInfo> UpdateSettingsAsync(HeatingSettingsInfo settings, CancellationToken cancellationToken = default)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out _))
        {
            Throw.UnknownTimeZone(settings.TimeZone);
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (settings.BoilerActuatorId is { } boiler && !await db.Actuators.AnyAsync(a => a.LogicalId == boiler, cancellationToken))
        {
            Throw.UnknownBoiler(boiler);
        }

        var row = await db.SettingsAsync(cancellationToken);
        row.Enabled = settings.Enabled;
        row.BoilerActuatorId = settings.BoilerActuatorId;
        row.TimeZone = settings.TimeZone;
        row.FrostFloor = settings.FrostFloor;
        row.TurnOnBelow = settings.TurnOnBelow;
        row.TurnOffAbove = settings.TurnOffAbove;
        row.MinimumOnMinutes = settings.MinimumOnMinutes;
        row.MinimumOffMinutes = settings.MinimumOffMinutes;
        row.GuardMargin = settings.GuardMargin;
        row.LeadCeiling = settings.LeadCeiling;
        row.MaximumRunMinutes = settings.MaximumRunMinutes;
        row.StaleAfterMinutes = settings.StaleAfterMinutes;
        await db.SaveChangesAsync(cancellationToken);

        logger.SettingsChanged(settings);
        return ToInfo(row);
    }

    /// <inheritdoc />
    public async Task<HeatingSettingsInfo> SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.SettingsAsync(cancellationToken);
        row.Enabled = enabled;
        await db.SaveChangesAsync(cancellationToken);

        logger.HeatingSwitched(enabled ? "on" : "off");
        return ToInfo(row);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<HeatingLevel, decimal>> GetLevelsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.LevelsAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<HeatingLevel, decimal>> SetLevelsAsync(
        IReadOnlyDictionary<HeatingLevel, decimal> temperatures,
        CancellationToken cancellationToken = default)
    {
        foreach (var (level, temperature) in temperatures)
        {
            HeatingQueries.CheckTemperature(temperature, $"The {level} level");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var row in await db.HeatingLevels.ToListAsync(cancellationToken))
        {
            if (temperatures.TryGetValue(row.Level, out var temperature))
            {
                row.Temperature = temperature;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LevelsChanged(temperatures);
        return await db.LevelsAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ZoneTargetInfo>> GetTargetsAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await db.SettingsAsync(cancellationToken);
        var levels = await db.LevelsAsync(cancellationToken);
        var holidays = await db.HeatingHolidays.AsNoTracking()
            .Where(h => h.Start <= now && h.End > now)
            .ToListAsync(cancellationToken);
        var zones = await db.ZonesWithSchedule().AsNoTracking().OrderBy(z => z.Name).ToListAsync(cancellationToken);

        return zones
            .Select(z => new ZoneTargetInfo(z.Id, z.Name, z.MinimumTemperature, TargetResolver.Resolve(settings, levels, z, holidays, now)))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<HeatingStatusInfo> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await db.SettingsAsync(cancellationToken);
        var status = await db.HeatingStatus.AsNoTracking().SingleAsync(cancellationToken);
        var zones = await db.HeatingZoneStatuses.AsNoTracking()
            .Join(db.HeatingZones, s => s.ZoneId, z => z.Id, (s, z) => new { Status = s, z.Name, z.MinimumTemperature })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        return new HeatingStatusInfo(
            settings.Enabled,
            status.BoilerOn,
            status.Reason,
            status.LastSwitchedAt,
            status.EvaluatedAt,
            zones
                .Select(x => new ZoneStatusInfo(
                    x.Status.ZoneId,
                    x.Name,
                    x.Status.Temperature,
                    x.MinimumTemperature,
                    x.Status.TargetTemperature,
                    Enum.Parse<TargetSource>(x.Status.TargetSource),
                    x.Status.Level,
                    x.Status.Lead,
                    x.Status.LeadDemand,
                    x.Status.GuardDemand,
                    x.Status.EvaluatedAt,
                    x.Status.ValvesOpen))
                .ToList());
    }

    private static HeatingSettingsInfo ToInfo(HeatingSettings s) =>
        new(
            s.Enabled,
            s.BoilerActuatorId,
            s.TimeZone,
            s.FrostFloor,
            s.TurnOnBelow,
            s.TurnOffAbove,
            s.MinimumOnMinutes,
            s.MinimumOffMinutes,
            s.GuardMargin,
            s.LeadCeiling,
            s.MaximumRunMinutes,
            s.StaleAfterMinutes);
}
